# Whats For Dinner

Helps a household decide what to cook for dinner.

Design: [docs/design.md](docs/design.md).

## Run locally

Requirements: .NET 11.0 SDK, MongoDB on `localhost:27017`, and the submodule with the spice mixes:

```bash
git submodule update --init
```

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

## Reminders

Web Push to the devices that switched them on in the profile (iPhone: only the app on the Home Screen). The sync process
sends them daily at 17:00 Europe/Berlin (job `send-week-reminders`). It needs one VAPID key pair per stage; without it
there are none. Create a pair with `npx web-push generate-vapid-keys`.

| Setting (env: `WebPush__…`) | Default |
|---|---|
| `WebPush:PublicKey` | empty; app and sync |
| `WebPush:PrivateKey` (secret) | empty; sync only |
| `WebPush:Subject` | `https://whatsfordinner.modmoto.dev` |
| `Prices:EdekaShop` | empty; sync only. Address of the Edeka merchant's online shop for the price comparison |

## Recipe files

Pictures and the generated recipe PDFs lie in `<path>/recipes/<recipeId>/`. The app serves them with signed links that expire; the key is `<path>/links.key` and is
created when missing. Smaller versions of pictures (`.w*.webp`) lie beside the originals and can be deleted any time.

| Setting (env: `Files__…`) | Default |
|---|---|
| `Files:Path` | `WhatsForDinner/files` in the local app data folder; in the container `/data/files` (volume) |

## Recipe archive

The admin page starts and stops the sync of all HelloFresh recipes; it never starts by itself. It runs in the sync
process for days (about 40 GB) and goes on where it ended.

| Setting (env: `Archive__…`) | Default |
|---|---|
| `Archive:KeepFreeGigabytes` | `5`: it stops when less is free on the disk of the files (compose: `ARCHIVE_KEEP_FREE_GB`) |

## Ingredient catalogue

`src/WhatsForDinner.Adapters.Ingredients/ingredients.jsonl`: one JSON object per line and ingredient, blank lines are allowed.
The admin page lists the names from recipes that are missing. `dotnet test` checks the file and names every mistake; the
app does not start with a broken one. A change needs a new build and applies to all recipes at once.

```json
{"id":"zwiebel-rot","name":"Rote Zwiebel","aliases":["rote Zwiebeln"],"kind":"Plant","aisle":"Produce","allergens":[]}
{"id":"olivenoel","name":"Olivenöl","kind":"Plant","aisle":"SaucesAndOils","allergens":[],"staple":true,"pack":"500 ml","gramsPerMl":0.92}
{"id":"hello-cajun","name":"Gewürzmischung „Hello Cajun“","kind":"Plant","aisle":"Spices","allergens":[],"substitute":"cajun-gewuerz"}
{"id":"mayonnaise","name":"Mayonnaise","aliases":["Mayo"],"kind":"OtherAnimal","aisle":"SaucesAndOils","allergens":["Eggs","Mustard"],"staple":true,"pack":"250 ml","gramsPerMl":0.95}
```

| Field | Rule |
|---|---|
| `id` | a-z, 0-9 and hyphens. Never change or reuse it, households' data refers to it |
| `name` | German, as the shopping list shows it |
| `aliases` | Other names in recipes. Case, punctuation and spacing make no difference. A name belongs to one ingredient only |
| `kind` | `Plant` (also salt, water), `OtherAnimal` (milk, egg, honey), `Fish` (also seafood), `Meat` (also broth, gelatine). In doubt the stricter one |
| `aisle` | One of `Aisle` (`src/WhatsForDinner.Domain/Recipes/Ingredient.cs`). `NotBought` never gets on a list |
| `allergens` | Required, `[]` if none. See below |
| `staple` | `true` if a pack lasts for several dishes; needs `pack`. Leave it out otherwise |
| `pack` | Content of a usual pack: whole number, space, `g`, `ml` or `piece`. Its unit is the one the pantry counts in and the shopping list shows |
| `gramsPerMl` | Rough weight of 1 ml (oil 0.92, honey 1.4, ground spices 0.5, dried herbs 0.2), so spoons, g and ml convert in the pantry. Required for a staple |
| `basic` | `true` if it is worth keeping at home (part of "Grundvorrat"); needs `pack`. Leave it out otherwise |
| `gramsPerPiece` | Rough weight of one piece, tin or pack. Needed if recipes give the same ingredient in pieces and in g |
| `substitute` | `id` of what to buy instead of a HelloFresh product. It must suit the same diets. For a spice mix only used if `external/hello_fresh_gewuerze` does not know it |
| `mixNames` | Names of it in the list of spice mixes, such as `Paprika` for the powder |
| `rare` | `true` if hardly anybody has it: it is bought unless the pantry knows it. Staples only |

### Spice mixes

The parts of HelloFresh's mixes come from the submodule
[hello_fresh_gewuerze](https://github.com/Schischu/hello_fresh_gewuerze) (GPL-3.0). The action
`update-spice-mixes` moves it to the latest commit every night if the tests pass. An ingredient there that the
catalogue does not know is shown by its name, but not bought; give a catalogue entry its name in `mixNames`.

- Same product in the shopping trolley = same ingredient. Cut, size, "geröstet", "gewachst" or "Bio" make no new one.
- "A/B" is split by itself, so add A and B. Only if it is one product, add the whole name as an alias.

### Allergens

The allergy filter and the recipe page add them to what HelloFresh declares, which often lacks what it expects at home.
A missing allergen can harm someone, a surplus one only hides a dish.

- List every allergen a usual shop product contains. In doubt, also if only some brands contain it, list it. "May contain
  traces" does not count.
- Only these 14 values: `Gluten` (wheat, spelt, rye, barley, oats), `Crustaceans`, `Eggs`, `Fish`, `Peanuts`, `Soy`,
  `Milk` (also lactose), `Nuts` (almonds, hazelnuts, cashews, ...; not peanuts, coconut or nutmeg), `Celery`, `Mustard`,
  `Sesame`, `Sulphites`, `Lupin`, `Molluscs`.
- Check what is made of several things: broth, stock, spice mixes and ketchup (`Celery`, spice mixes and dressings also
  `Mustard`), vinegar, wine, dried fruit and prawns (`Sulphites`), soy sauce (`Soy`, `Gluten`), pesto (`Milk`, `Nuts`),
  mayonnaise (`Eggs`, `Mustard`), fresh pasta and dough (`Gluten`, often `Eggs`), bread (`Gluten`, often `Sesame`,
  `Milk`), breaded or marinated products, sausages (`Celery`, `Mustard`), Worcester sauce (`Fish`, `Gluten`).
- A HelloFresh mix has at least the allergens of its substitute added.
- `dotnet test` compares names with allergens ("sahne" needs `Milk`). If it names a product that really lacks the
  allergen, add an exception to `ObviousAllergens` in `tests/WhatsForDinner.Adapters.Tests/IngredientAllergenTests.cs`;
  never drop the rule. The test only sees what the name says, it does not replace the check.

## PWA

The service worker only caches in the published build. Test offline:

```bash
dotnet publish src/WhatsForDinner.Adapters.Rest -c Release -o artifacts/app
```

```bash
dotnet artifacts/app/WhatsForDinner.Adapters.Rest.dll --contentRoot artifacts/app --urls http://localhost:5180
```

Open the page once, stop the server, reload.

## Sync container

`docker-compose.yml` runs the sync jobs in a container of their own (`whats-for-dinner-sync`, same image). It stores
files through the app's `/api/upload` (`UPLOAD_URL`, `FILES_UPLOAD_KEY`). It goes out
through NordVPN (`whats-for-dinner-vpn`, Gluetun), because HelloFresh refuses the server's own address. The sync shares
that container's network: after recreating the VPN container, recreate the sync too.

## Release (Azure DevOps)

One Docker image for the app (port 80) and the sync process. The server runs the app only; the sync runs in its own
container (see "Sync container").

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
| `FILES_UPLOAD_KEY` (secret) | at least 32 characters, used by app and sync | same or own value |
| `FILES_PATH` | `/data/files` (path in the container, volume `files-whats-for-dinner-prod`) | same, volume `…-dev` |
| `NORDVPN_USER`, `NORDVPN_PASSWORD` (secret) | NordVPN's service credentials (Nord Account, "Set up NordVPN manually") | same |
| `VPN_COUNTRY` | `Germany` | same |
| `PRICES_EDEKA_SHOP` (optional) | the Edeka merchant's online shop for the price comparison, variable group | same |
| `WEBPUSH_PUBLIC_KEY`, `WEBPUSH_PRIVATE_KEY` (secret) | VAPID key pair (see "Reminders") | own pair |
| `OPERATOR_NAME`, `OPERATOR_STREET`, `OPERATOR_CITY`, `OPERATOR_EMAIL`, `OPERATOR_PHONE` (optional) | who runs the app, shown publicly on `/imprint` and `/privacy`; locally `Operator:…` in user secrets | same |

3. Domain (https://whatsfordinner.modmoto.dev, test https://test.whatsfordinner.modmoto.dev) and database backup: repo `modmoto/host-bootstrap`.
4. Sign-in: client `whats-for-dinner` in the repo `modmoto/IdentityServer`; give admins the role `admin-whats-for-dinner` in the
   admin UI of each stage (`/admin` of the identity provider).
