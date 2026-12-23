# WhatsForDinner – Design

## Purpose

Helps a household decide what to cook for dinner.

## Target workflow

1. The app suggests dishes.
2. The user picks 2-3 dishes.
3. The app compares what their ingredients cost at REWE, Aldi Süd and Edeka.
4. "Order at REWE" leads to a filled REWE basket.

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
| 6 | Recipes come from hellofresh.de: the recipe sitemap plus the data embedded in each recipe page, no login | All content is public |
| 7 | Recipe data and file paths in MongoDB, images and PDF cards as files in a volume, behind a port (no GridFS) | Keeps the database and its backup small; storage can be swapped |
| 8 | The HelloFresh sync downloads everything, including all PDF cards and images; the app never links to HelloFresh | Everything is available locally |

## HelloFresh source (checked 2026-12-23, small sample)

- List: `https://www.hellofresh.de/sitemap_recipe_pages.xml`, about 13,200 URLs with `lastmod`. `/recipes/market/`
  pages in the sample had no recipe data.
- Recipe page: JSON in `<script id="__NEXT_DATA__">` (the object with `ingredients` and `cardLink`), also
  `application/ld+json` of type `Recipe`. Unofficial, the format can change at any time.
- Content: name, headline, description, main image, ingredients with amounts per yield (mostly 2, 3 and 4 persons),
  ingredient images, allergens, steps (mostly with images), nutrition, times, difficulty, cuisine, tags, utensils,
  rating. In the embedded JSON `prepTime` was longer than `totalTime`.
- PDF card: `cardLink`, `https://www.hellofresh.de/recipecards/card/<id>-de-DE.pdf`, 2.4 MB in the one checked.
- Images: `https://img.hellofresh.com/f_auto,q_auto,w_<width>/hellofresh_s3<imagePath>`, about 215 KB at width 1200.
- `robots.txt` does not block recipe pages. A keyword search of the terms (`/about/agb`) found no scraping clause.
  Texts and photos are protected by copyright; showing them to other users is a legal risk.

## REWE basket (checked 2026-12-23, as a guest, one recipe)

- REWE's recipe pages send a form `POST https://www.rewe.de/api/recipes/mapping?servings=<n>` with the field `data` =
  the schema.org `Recipe` as JSON. It also worked when sent from hellofresh.de with HelloFresh's `Recipe`.
- The result is `https://www.rewe.de/shop/recipes/mapping/<hash>`: a product per ingredient, amounts and products can
  be changed, one button puts all into the basket. Pantry items (oil, butter, salt, pepper, water) are left out.
- Test (Korma curry, 2 servings): 12 products, 36.19 EUR. Wrong matches: curry paste -> vanilla paste, naan -> rye
  bread. Delivery needs at least 50 EUR.
- After the cross-site POST the shop asked for the postcode again; a reload of the result page showed the products.
- A plain server `POST` to the mapping worked (302 to the result page), a plain request to the product search got 403.
  The result page fetched without a chosen market holds no prices; choosing a market from the server is not tested.
- Filling the user's basket has to happen in the user's browser. Undocumented, can change at any
  time; REWE's terms of use are not checked. Not tested with a signed-in account or on a phone.

## Other online shops (web search 2026-12-23, not tested)

- Picnic: delivers in parts of Germany, only unofficial app API (needs the user's Picnic account).
- Knuspr: Munich, Frankfurt, Berlin; only community clients on a reverse engineered API.
- Edeka: no nationwide fresh delivery, each market decides; app "EDEKA Abhol- & Lieferservice".
- Aldi: only Aldi Süd ("meinALDI"), a test around the western Ruhr area and Lower Rhine; none from Aldi Nord.

## Price sources in the household's area (checked 2026-12-24)

Goal: a shopping list with the prices at REWE (online and in store), Edeka and Aldi Süd, and what an online order at
REWE would cost.

- REWE: delivery and pickup offered. Online prices per market; a plain server request gets 403. Whether shelf prices
  in the store are the same is not checked.
- Aldi Süd: prices per store on aldi-sued.de (search `/suchergebnisse?q=`), store chosen in the browser; a plain
  server request gets 403. No delivery here.
- Edeka: the merchant Piston delivers here (Tue, Thu, Sat 9-14) and has an online shop with prices
  (`piston-karlsbad-langensteinbach.edeka.shop`, search `index.php?cl=search&searchparam=`). Readable with a plain
  request, `robots.txt` asks for 2 s between requests. Minimum order and fee not found. Whether shelf prices are the
  same is not checked.

## Open points

- How to get REWE and Aldi prices (not decided): in the user's browser, for example with an extension. Blocks against
  server requests are not circumvented.

- Compare basket prices across shops (idea): one port per shop, own table ingredient -> shop product. Which shops
  depends on the household's location.

- REWE basket button on the recipe page (not decided, not built).

- HelloFresh sync (not built yet): adapter `Adapters.HelloFresh`, at most one request per second (first run about
  4 hours), later runs only load changed recipes.
- Recipe files: port `IRecipeFiles`, volume path configurable (also in `docker-compose.yml`), layout
  `<volume>/recipes/<recipeId>/`. An `<img>` sends no token, so the API hands out short-lived signed links.
- The volume needs room for all PDF cards (up to about 30 GB) plus images.


- Replace the placeholder icons (`wwwroot/icon-*.png`, `favicon.svg`).
- Remove the Hello World example (greetings, `FakeGreetingSource`) with the first real feature.
