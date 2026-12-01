# WhatsForDinner – Design

## Purpose

Helps a household decide what to cook for dinner.

## Architecture

Hexagonal (ports & adapters). UI is replaceable, the API is the only interface.

## Decisions

| # | Decision | Why |
|---|----------|-----|
| 1 | Blazor WebAssembly PWA, hosted by the REST project | One origin, one deployment, works offline |
| 2 | MongoDB for data and Hangfire jobs | One database to run and back up |
| 3 | Separate sync process, same container | Slow or failing syncs do not affect the API |
| 4 | Sign-in with the shared identity provider, role `admin-whats-for-dinner` | One account for all apps, no passwords stored here |
| 5 | Only role `premium-whats-for-dinner` (or admin) may use the app; everyone else sees "You are not a premium user yet. Please contact Moto." | Closed beta, access is granted per user at the identity provider |

## Open points

- Replace the placeholder icons (`wwwroot/icon-*.png`, `favicon.svg`).
- Remove the Hello World example (greetings, `FakeGreetingSource`) with the first real feature.
