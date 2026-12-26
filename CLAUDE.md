# Whats For Dinner

Purpose: Helps a household decide what to cook for dinner.

Design, decisions and open points: [docs/design.md](docs/design.md). Running and release: [README.md](README.md).

## Working style (requested by the user)

- Talk to the user in German, short and concise, no AI fluff. UI texts are German. Everything else in the repo (routes,
  code, comments, docs, domain terms) is in English.
- Few comments in code: only a short comment above a type or function whose name does not say enough, none inside
  function bodies unless the reason cannot be seen from the code.
- Strict DDD + hexagonal: logic only in domain/application, UI replaceable, UI without its own logic.
- Mobile first: check every UI change at 375px.
- Commit and push to `main` (repo `modmoto/WhatsForDinner`) after every step.
- Record decisions in the design doc (table "Decisions"), open work in its section "Open points".

## Architecture

- `Domain`: business rules, no dependencies. Also runs in the browser.
- `Application`: use cases and ports (`Ports/`), depends on `Domain`.
- `Adapters.*`: implement or drive the ports. `Rest` serves the API and hosts the Blazor WebAssembly app, `Sync` runs
  the Hangfire jobs, `Mongo` stores data and jobs. Each external system gets its own adapter project.
- `Web`: Blazor WebAssembly PWA, depends on `Contracts` and `Domain` only.
- `Contracts`: DTOs shared by API and app.

## Configuration and secrets

- Settings in `appsettings.json`, overridden by env vars (`Section__Key`). Every new variable also goes into
  `docker-compose.yml`, with its value in `deploy/test.env` and `deploy/prod.env` or, if secret, in the
  variable groups `whats-for-dinner-test` and `whats-for-dinner-prod` plus an export in `deploy/deploy-stage.yml`.
- Local secrets in user secrets, on servers env vars. Never print, log or commit them.

## Pitfalls

- Mac: `/usr/local/share/dotnet` must come first in the PATH (otherwise `~/.dotnet/dotnet`).
- `wwwroot/index.html` loads `_framework/blazor.webassembly.js` without a fingerprint placeholder – otherwise the
  published PWA hangs on "Loading".
- The service worker only works in the publish build.
- Signing in needs the client at the identity provider, also for `http://localhost:5180`.
- Endpoints that need a sign-in must be listed in `BearerWhenSignedIn.NeedsSignIn`, so a dead provider shows as
  "no connection" instead of "no access".
- Hangfire.Mongo needs `CheckQueuedJobsStrategy.TailNotificationsCollection` (standalone mongod without a replica set).
- A new project must be added to the `Dockerfile` (`COPY` of its csproj) and to the solution file.
- UI checks without touching local data: run with `Mongo__Database=whatsfordinner_uitest`.
