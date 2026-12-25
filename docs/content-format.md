# Question format and review

Questions are JSON files that follow [questions.v1.schema.json](../content/schema/questions.v1.schema.json).
[example.json](../content/schema/example.json) has one of each kind; it is a test fixture, not learning content.

**The question bank is not in Git.** `content/questions/` is ignored because this repository is public and the files
contain the answers. Keep a private copy: the database has the imported questions, but Git does not.

## Fields

| Field | Rule |
|---|---|
| `id` | Permanent. Lowercase words with hyphens, up to 80 characters. |
| `version` | 1 for a new question, then the next number. |
| `reviewState` | Always `draft`. Publishing happens only in the app. |
| `origin` | `human` or `aiDraft`. Reviewers see a warning on AI drafts. |
| `track`, `topic` | Existing slugs, listed in `Domain/Curriculum/InitialCurriculum.cs`. The topic must belong to the track. |
| `level` | `junior`, `mid`, `senior` or `staff`: who should be able to answer. |
| `difficulty` | 1 to 5: how hard it is for that person. Separate from level. |
| `format` | `singleChoice`, `multipleChoice`, `codeReading`, `debugging` or `written` |
| `dialect` | Required for SQL, and only for SQL: `standard`, `postgresql` or `tsql`. |
| `runtime` | What it assumes, such as `TypeScript 6, strict`. Required for TypeScript. |
| `title`, `prompt`, `explanation` | Required. Titles and tags are searchable, so they must not give the answer away. |
| `hint`, `tags`, `prerequisites`, `references` | Optional. Prerequisites are topic slugs. References need https. |

## Answer keys

- `singleChoice`: 2 to 6 `options`, exactly one with `"correct": true`.
- `multipleChoice`: at least two correct options and at least one that is not.
- `codeReading` and `debugging`: a code block in the prompt, and either options with one correct answer, or a `rubric`
  and an `answer`.
- `written`: a `rubric` of 2 to 8 points and a model `answer`.

Each option can have a `rationale`, shown after the answer is revealed.

Text supports paragraphs, `- ` lists, `` `code` `` and fenced code blocks. Anything else, including HTML, is shown as
plain text.

## Import

In the app, use **Admin → Import questions**. On the server:

```powershell
cd src/FullStackInterview.Api
dotnet run -- import-questions ../../content/questions --dry-run
dotnet run -- import-questions ../../content/questions
```

- An import is all or nothing, and it reports every problem that it finds.
- Repeating an import changes nothing, even if a draft was edited in the app afterward.
- A version never changes through an import. To change a question, raise `version`. The previous version must be
  published or archived first.

## Workflow

Draft → In review → Published → Archived. A reviewer can also return a question to draft.

Only drafts can be edited. Changing a published question starts a new version, and learners keep the old one until the
new one is published. Versions are never deleted, so later phases can link an attempt to the exact text that was shown.

## Review checklist

The app asks a person to confirm all five before publishing:

1. The answer is technically correct. Run the code where possible.
2. The explanation is accurate and clear.
3. The level and difficulty fit.
4. The wording is original.
5. The version, runtime or SQL dialect it assumes is stated and right.

## Targets

| Track | First batch | Goal |
|---|---:|---:|
| C#/.NET | 12 | 60 |
| JavaScript | 12 | 45 |
| TypeScript | 12 | 45 |
| SQL | 12 | 50 |

The first batch of 48 exists as AI drafts. **None has been reviewed by a person.**

## Coding challenges (Phase 4, not built)

Challenges will follow the same pattern: a permanent `Challenge` with fixed, numbered `ChallengeVersion` rows and the
same review workflow. A version will add the language and runtime, starter code, limits for time and memory, and tests
marked visible or hidden. Hidden tests are answer keys and follow the same rules as answers here.
