# WhatsForDinner

Helps a household decide what to cook for dinner.

Design: [docs/design.md](docs/design.md).

## Run locally

Requirements: .NET 11.0 SDK, MongoDB on `localhost:27017`.

App and API (http://localhost:5180):

```bash
dotnet run --project src/WhatsForDinner.Adapters.Rest --launch-profile http
```

Sync process (http://localhost:5181, jobs at `/hangfire`). It reads HelloFresh's weekly menus daily at 04:00 UTC and on
`POST /sync`; outside Development also at a start if the last run is old or missing. A first run takes a while (one request
per second):

```bash
dotnet run --project src/WhatsForDinner.Adapters.Sync --launch-profile http
```

Tests:

```bash
dotnet test
```

In Rider: use the shared run configs from `.run/`.

## Sign-in

OpenID Connect with `modmoto/IdentityServer`; the app is a public client (`whats-for-dinner`, code flow with PKCE), no secret
anywhere. The API (except `/api/auth-config`) needs role `premium-whats-for-dinner` or
`admin-whats-for-dinner`; the app shows everyone else a notice instead of the page.

| Setting (env: `Auth__…`) | Default |
|---|---|
| `Auth:Authority` | `https://identity.modmoto.dev`; in Development `https://test.identity.modmoto.dev` |
| `Auth:ClientId` | `whats-for-dinner` |
| `Auth:Audience` | `whats-for-dinner-api` |

The provider needs the client with the redirect URIs `{app}/authentication/login-callback` and
`{app}/authentication/logout-callback` (local: `http://localhost:5180`). Admins carry the role `admin-whats-for-dinner` and
get `/admin` (sync, job dashboard).

## Recipe files

Pictures and PDF cards lie in `<path>/recipes/<recipeId>/`. The app serves them with signed links that expire.

| Setting (env: `Files__…`) | Default |
|---|---|
| `Files:Path` | `WhatsForDinner/files` in the local app data folder; in the container `/data/files` (volume) |

## PWA

The service worker only caches in the published build. Test offline:

```bash
dotnet publish src/WhatsForDinner.Adapters.Rest -c Release -o artifacts/app
```

```bash
dotnet artifacts/app/WhatsForDinner.Adapters.Rest.dll --contentRoot artifacts/app --urls http://localhost:5180
```

Open the page once, stop the server, reload.

## Release (Azure DevOps)

One Docker image for the app (port 80) and the sync process. The sync only listens inside the container (`SYNC_URLS`).

```bash
docker build -t whats-for-dinner .
```

1. New pipeline → GitHub → this repo → "Existing Azure Pipelines YAML file" → `/azure-pipelines.yml`, name
   `whats-for-dinner.build`. It tests and pushes `modmoto/whats-for-dinner` to Docker Hub (service connection `official-docker-modmoto`).
2. Release in Azure DevOps: takes `docker-compose.yml` (artifact of the build) and runs it on the server.

| Variable | Prod | Test |
|---|---|---|
| `CONTAINER_SUFFIX` | `prod` | `dev` |
| `DB_PORT` | full thousand | +1 |
| `DB_SECRET` (secret) | letters and digits only; password of `admin`, applied on the first start only | own value |
| `TAG` | build id of the artifact | build id of the artifact |
| `IDENTITY_BASE_URI` | `identity.modmoto.dev` | `test.identity.modmoto.dev` |
| `FILES_PATH` | `/data/files` (path in the container, volume `files-whats-for-dinner-prod`) | same, volume `…-dev` |

3. Domain (https://whatsfordinner.modmoto.dev, test https://test.whatsfordinner.modmoto.dev) and database backup: repo `modmoto/host-bootstrap`.
4. Sign-in: client `whats-for-dinner` in the repo `modmoto/IdentityServer`; give admins the role `admin-whats-for-dinner` in the
   admin UI of each stage (`/admin` of the identity provider).
