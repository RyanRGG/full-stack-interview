# FullStackInterview

Mobile-first interview preparation for software engineers: C#/.NET, JavaScript, TypeScript and SQL.

**Status: Phase 2 of 9.** Accounts, onboarding, settings, and a question bank with search, bookmarks and an admin review
workflow. Learners see questions only after a person publishes them. Practice, coding, mock interviews and progress are
not built; the app labels them as not available yet.
See [docs/product-roadmap.md](docs/product-roadmap.md).

## Run it

You need the .NET 10 SDK and Node.js 24 or later (`winget install OpenJS.NodeJS.LTS`).

```powershell
./scripts/dev.ps1
```

Open http://localhost:5173. The first run creates a SQLite database in `src/FullStackInterview.Api/App_Data`.

Development email is not sent. Each message is a text file in `src/FullStackInterview.Api/App_Data/mail`;
open the link in it to confirm an account or reset a password. To use smtp4dev instead, set `Email__Mode=Smtp`,
`Email__Host=localhost`, `Email__Port=25`, `Email__From=dev@example.com` and `Email__AllowInsecure=true`.

To start the two halves separately, run `dotnet run --project src/FullStackInterview.Api`, and `npm install` then
`npm run dev` in `src/FullStackInterview.Web`.

## Make someone an administrator

Registration never grants administrator access. Register and confirm the account, then on the server:

```powershell
cd src/FullStackInterview.Api
dotnet run -- grant-admin you@example.com     # or revoke-admin
```

The person must then sign in again.

## Add questions

Run these from `src/FullStackInterview.Api`, or use **Admin → Import questions** in the app:

```powershell
dotnet run -- migrate
dotnet run -- import-questions ../../content/questions   # add --dry-run to only check
```

Imported questions are drafts. Review and publish them under **Admin**. The question files are not in Git; see
[docs/content-format.md](docs/content-format.md).

## Test

```powershell
dotnet test
cd src/FullStackInterview.Web
npm run lint; npm test; npm run build
npx playwright install chromium   # once
npm run e2e                       # tests the last build
```

PostgreSQL tests are **skipped** unless `FSI_TEST_POSTGRES` holds a connection string for a server where the user
may create databases, such as `Host=localhost;Username=postgres;Password=...;Database=postgres`. CI always runs them.

## Change the database

Each provider has its own migrations. Add both, with the same name:

```powershell
dotnet tool restore
dotnet ef migrations add NAME -p src/FullStackInterview.Infrastructure -s src/FullStackInterview.Api --context SqliteAppDbContext -o Data/Migrations/Sqlite
dotnet ef migrations add NAME -p src/FullStackInterview.Infrastructure -s src/FullStackInterview.Api --context PostgresAppDbContext -o Data/Migrations/Postgres
```

Development applies migrations at startup. Production does not; run the `migrate` command.

## Deploy

1. Run `npm run build`, then `dotnet publish src/FullStackInterview.Api -c Release`. The API serves the web app.
2. Configure the variables in [.env.example](.env.example). Production refuses to start without real email settings.
3. Run `FullStackInterview.Api migrate`, then start `FullStackInterview.Api` behind HTTPS.

`/health/live` reports that the process is running; `/health/ready` also checks the database.
Read [docs/security.md](docs/security.md) before going public.
