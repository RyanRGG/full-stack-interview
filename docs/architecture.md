# Architecture

A modular monolith. The API serves the built web app, so both share one origin and sign-in uses cookies.

| Project | Holds |
|---|---|
| `Domain` | Curriculum, question and learner profile rules. No dependencies. |
| `Infrastructure` | EF Core, Identity, migrations, email |
| `Api` | HTTP endpoints, security configuration, operator commands |
| `Web` | React and TypeScript SPA |

## Decisions

- **No `Application` project.** Endpoints call EF Core and the domain directly. Add a layer when logic is shared by
  more than one caller.
- **One model, two database contexts.** `SqliteAppDbContext` and `PostgresAppDbContext` derive from `AppDbContext`
  only to own separate migrations. Integration tests run every case on both providers.
- **Private by default.** The `/api` group requires sign-in. A test lists the public endpoints and fails when that
  list changes.
- **No user ids in learner routes.** The server takes the learner from the session, so one learner cannot address
  another's data.
- **Curriculum seeding only adds.** Startup inserts missing tracks and topics and never overwrites edits.
- **Mobile first.** Base CSS targets phones, with a bottom tab bar. From 56rem wide, a sidebar replaces it.
- **Dates.** Timestamps are UTC. The interview date is a calendar date with no time zone. The server accepts
  yesterday (UTC), because that can still be today for the learner.
- **TypeScript is held at 6.0** until typescript-eslint supports 7.

- **Questions have fixed versions.** A `Question` is only an id. Its text and key belong to a `QuestionVersion`, which
  can be edited only as a draft. Unique indexes allow one published and one open version per question, and a revision
  number stops one administrator from overwriting or approving something they have not seen.
- **Options, rubrics and references are JSON columns** of the version, because they are only ever read and replaced with it.
- **Separate types for learners.** The types sent before a reveal have no field for a key, reason, rubric or explanation.
  Only `POST /api/questions/{key}/reveal` sends those.
- **Search covers titles, prompts and tags.** Searching answers or hints would reveal what they contain.
- **The import code is the authority on the format.** The JSON Schema repeats its rules for editors. Tests break the same
  example in the same ways against both.

## Known limitations

- The question editor saves only complete, valid drafts.
- Search matches parts of words and scans the published questions. That suits hundreds of questions, not many thousands.
- Queued email is held in memory, so messages pending at shutdown are lost. The learner can request another.
- Rate limits are counted separately in each server instance.
- API types in `Web/src/lib/api.ts` are written by hand. Development serves the OpenAPI document at `/openapi/v1.json`.
