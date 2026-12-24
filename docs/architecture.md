# Architecture

A modular monolith. The API serves the built web app, so both share one origin and sign-in uses cookies.

| Project | Holds |
|---|---|
| `Domain` | Curriculum and learner profile rules. No dependencies. |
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

## Known limitations

- Queued email is held in memory, so messages pending at shutdown are lost. The learner can request another.
- Rate limits are counted separately in each server instance.
- API types in `Web/src/lib/api.ts` are written by hand. Development serves the OpenAPI document at `/openapi/v1.json`.
