# Whats For Dinner – Design

## Purpose

Rebuilds the HelloFresh experience for a household, without the box: the app proposes dishes every week, the household
picks, the app turns the picks into a shopping list.

## Features

**Week**
- Each week holds N dishes (setting, default 3). If nobody does anything, the app has already picked them.
- Varied proposals with picture to choose from, sensibly sorted. How many is a setting; default: as many as HelloFresh's
  menu of that week (about 70-110). Weekly only, no other interval.
- Mix: wishes such as one meat, one fish, one vegetarian dish. Set in general, can be changed for one week.
- On each card: the stars of a rated recipe, else a badge "new".
- One PDF to print for this week, the next or both: a cover with the dishes, then every recipe.

**Reminders**
- Push message to a device that switched them on (offered on the week page, later in the profile): from Monday, every evening, until someone of the household
  has looked at the next week.

**Recipes**
- Browse all recipes by category (pasta, pumpkin, Chinese, ...), search, favorites.
- Every list of recipes can be narrowed to ingredients, such as minced meat; the ones used last are offered again.
- "Do not propose again" per recipe; blocked dishes are listed in their own tab and can be unblocked.
- Rating of 1-5 stars, one per recipe and household.
- Own recipes with photo; they are proposed now and then.

**Profile** (of the household)
- Diet (vegetarian, vegan), allergies and intolerances, ingredients never to eat. They filter proposals and browsing.

**Shopping**
- One list per week, sorted by aisle, amounts merged across dishes (100 g + 100 g rice = 200 g), pantry considered.
- Copy as text. Later: filled REWE basket, price comparison, maybe Apple Notes again.

**Pantry**
- What is at home, with amount. Maintained in the pantry or ticked off from a recipe or the list.
- Recipe cards and the recipe page show how many of a recipe's ingredients are at home ("7/10 Zutaten da").
- Every list of recipes can be sorted: ingredients at home, quickest, fewest calories.
- Basic stock ("Grundvorrat"): what is worth having at home, to buy in one go.
- Staples: a dish needs 3 ml pumpkin seed oil, the shop sells 200 ml. The bottle is bought once, the app estimates how
  long it lasts and asks a bit early "still there?". The household can also mark it as empty.

**Household**
- Invite and remove people. Everyone sees and may change everything.

## Domain model

Code and docs use the English term, the UI the German one.

| Context | Aggregate | UI term | Holds |
|---|---|---|---|
| Recipes | `Recipe` | Rezept | Name, picture, steps, ingredients per serving count, allergens, categories, source (HelloFresh or household) |
| Recipes | `Ingredient` | Zutat | Name, aliases, aisle, kind (meat, fish, other animal, plant), staple yes/no, usual pack size, substitute |
| Households | `Household` | Haushalt | Members, invitations, settings (dishes per week, servings, mix), diet profile |
| Households | `RecipeRecord` | – | Per household and recipe: rating, favorite, blocked, times cooked, last cooked |
| Planning | `WeekPlan` | Woche | Per household and ISO week: proposals, picked dishes with servings, mix of this week |
| Shopping | `ShoppingList` | Einkaufsliste | Calculated from week and pantry; only ticks are stored |
| Pantry | `PantryItem` | Vorrat | Per household and ingredient: last count, what was bought since. The rest is calculated |

A staple (UI: Vorratsartikel) is an ingredient bought in a pack that lasts for several dishes. Its price later counts as
"stock-up" (UI: Vorratskauf), separate from the cost of the week.

### Rules

**Diet profile**
- A filtered recipe is never proposed; browsing hides it.
- Vegetarian/vegan: from the recipe's tag, otherwise from the kinds of all its ingredients. Unknown ingredient = not
  suitable.
- Allergens come from the source, plus those the catalogue knows of the ingredients and their substitutes; the recipe
  page shows both. No allergen data of the source, or an ingredient the catalogue does not know = filtered as soon as
  the household has set an allergy. So is one whose source declares something we do not know. "May contain traces"
  only filters if switched on.
- Never eat: filtered if the ingredient, or the substitute bought for it, is on the list. Unknown names do not filter.
- The UI says that products from the shop can contain other allergens than HelloFresh's.

**Proposals**
1. Filter by diet profile; drop recipes without ingredients, steps or picture, dishes rated 1-2 and blocked dishes, in any version of the same name. The same name
   (without "doppelt", "Große Portion") is proposed once.
2. Score: in HelloFresh's menu of that week, favorite, rated 4-5, own recipe not proposed in the last four weeks; far
   behind if cooked in the last six weeks. Equally good: more staples at home first, then the menu's order.
3. Pick the N dishes of the week: the mix wishes first, one dish per wish, then the rest. At most a quarter of the
   picked dishes (rounded up) share a main ingredient or a cuisine or are own recipes. These limits give way before a
   place stays empty. A wish nobody can fill becomes a normal dish, the UI says so.
4. The other proposals follow by score, equally good ones mixed. Proposals are stored, so the page does not change on
   reload.

**Week**
- This week and the next one can be planned; weeks and days count in Europe/Berlin.
- Created when it is opened for the first time; no deadline, the plan can always be changed until the week is over.
- Until the household chooses, the dishes are the app's suggestions; the week page warns about that. Any recipe the
  diet profile allows can be planned from the recipes, for each open week. A suggestion can also be kept as it is.
- A planned dish takes the place of a removed one, else a free place, else of the last suggestion. If all dishes are
  chosen, the app asks which one to give up.
- A removed dish leaves its place free until another is planned; it is stored as skipped. Every dish is cooked for
  the servings of the household.
- A week has the general mix of the household until it gets one of its own.
- An open week is computed again when it is opened and the dishes per week, default servings, number of proposals,
  mix, menu, set of suitable recipes or the dishes of an earlier week have changed. Chosen dishes keep their places as
  long as they may be proposed; the others are picked again.
- When a week is over, its dishes count as cooked unless marked as skipped.

**Reminders**
- Due at 17:00 Europe/Berlin. The week is always the next one, so a new one starts on Monday.
- "Looked at" = the week page or its proposals in the recipes were shown for that week.

**Shopping list**
- Amounts are merged per `Ingredient`, not per source name. g and ml are summed, 1 tbsp = 15 ml, 1 tsp = 5 ml. Units
  that do not convert stay side by side ("carrots: 2 pcs + 200 g"), nothing is guessed. The sum is rounded up.
- "Oregano/Minze" is split into two ingredients. HelloFresh spice mixes get a substitute from the shop.
- An unknown ingredient, also "A/B" with one unknown part, is listed at the end under the name of the recipe.
- Water never appears. Staples such as salt, pepper and oil are listed separately (UI: "Hast du wahrscheinlich").
- What the pantry covers is left out. An empty staple is listed with the amount of its pack.
- A tap on an item ticks it off: under "Hast du wahrscheinlich" as "have it", everywhere else as "bought". It opens again when the week needs more of it than at the time of
  ticking; a ticked staple stays ticked until it is marked as empty.
- The text for copying has one line per open item, the open staples last under a heading.
- With an item ticked as "bought", every dish of that week counts as chosen: a new menu or other settings of the
  proposals do not swap it any more. A dish the household may no longer eat is still replaced.

**Pantry**
- Dishes of a week over are subtracted, planned dishes are reserved. Ticking a staple as bought adds its pack.
- "Have it" for something the pantry knew nothing about, or thought used up, means a full pack.
- The estimate subtracts 20 % more than the recipe says; planned dishes are reserved with the recipe's amount. The app
  asks "still there?" when the rest does not cover the planned dishes or falls below a quarter of the pack, without a
  usual pack of what was counted last.

**Household**
- Created at the first sign-in. Invitation: link, one use, valid for 7 days. Whoever joins leaves the old household;
  whoever is removed gets a new empty one.

## Architecture

Hexagonal (ports & adapters). UI is replaceable, the API is the only interface. One folder per context in `Domain` and
`Application`. Every request works on the household of the signed-in user (claim `sub`); the client never sends a
household id.

| Port | Adapter | Purpose |
|---|---|---|
| `IRecipeSource` | `Adapters.HelloFresh` | Weekly menus, recipe list, recipe data, files |
| `IRecipeFiles` | `Adapters.Files` | Images and recipe PDFs in the volume |
| `IRecipeRepository`, `IHouseholdRepository`, `IRecipeRecordRepository`, `IWeekPlanRepository`, `IShoppingTickRepository`, `IPantryRepository` | `Adapters.Mongo` | Data |
| `IIngredientRepository` | `Adapters.Ingredients` | Ingredient catalogue from the seed file |
| `IReminderRepository` | `Adapters.Mongo` | Subscribed devices, weeks looked at |
| `IPushSender` | `Adapters.WebPush` | Web Push with the VAPID keys |
| `IBasketHandover` | `Adapters.Rewe` | Words the list for REWE and builds the form that the browser sends |
| `IPriceSource` | `Adapters.Edeka`, `Adapters.Aldi` | Product search with prices |
| `IPriceRepository` | `Adapters.Mongo` | Found products and the last comparison of a week |

Copying, sharing and posting the form to REWE happen in `Web`; the content comes from the API.

## Decisions

| # | Decision | Why |
|---|----------|-----|
| 1 | Blazor WebAssembly PWA, hosted by the REST project | One origin, one deployment, works offline |
| 2 | MongoDB for data and Hangfire jobs | One database to run and back up |
| 3 | Separate sync process, same container | Slow or failing syncs do not affect the API |
| 4 | Sign-in with the shared identity provider, role `admin-whats-for-dinner` | One account for all apps, no passwords stored here |
| 5 | Role `premium-whats-for-dinner` (or admin) gives access; new users have 7 days without it, then they see a notice whom to contact | Closed beta, access is granted per user at the identity provider; new people can try the app at once (193) |
| 6 | Recipes come from hellofresh.de: the public weekly menus and the recipe sitemap plus the data embedded in each recipe page, no login | All content is public |
| 7 | Recipe data and file paths in MongoDB, images and recipe PDFs as files in a volume, behind a port (no GridFS) | Keeps the database and its backup small; storage can be swapped |
| 8 | The HelloFresh sync downloads all images, no PDF cards (they are generated, 144); the app never links to HelloFresh | Everything is available locally |
| 9 | UI texts are German, directly in the `.razor` files; code, routes, docs and domain terms stay English | Recipes and users are German; one language needs no translation layer |
| 10 | The domain reports errors as codes, `Web` holds the German texts | Keeps UI texts out of the domain |
| 11 | One rating per recipe and household | Simple; the household agrees on a number |
| 12 | Last write wins, no concurrency checks | Few users, low volume |
| 13 | All data belongs to the household, never to a person | Everyone works on the same data |
| 14 | Weekly menus are synced first, the archive of about 12,300 recipes later | About 100 current, complete dishes per week in minutes instead of days |
| 15 | Own `Ingredient` catalogue; names are assigned from a seed file, unknown names show up in the admin page | Merging, aisles, diet, pantry and shop search all need it |
| 16 | The shopping list is calculated, not stored | It cannot get out of step with week and pantry |
| 17 | Dropped by 140: Data goes to Apple Notes one way and is only appended | The household's own entries are never overwritten |
| 18 | Test fixtures hold made-up recipes in HelloFresh's format | No copied content in the repo |
| 19 | The HelloFresh sync may be built and started, weekly menus first | Approved by the user |
| 20 | The number of proposals is a household setting, default: all dishes of the week's menu | The user wants to see as much as HelloFresh shows |
| 21 | Invited people need the premium role, the admin grants it once | Closed beta |
| 22 | 2 servings by default, changeable per dish (per dish: replaced by 146) | Household size |
| 23 | Dishes of a week that is over count as cooked unless marked as skipped | The pantry needs no tap after every meal |
| 24 | Replaced by 195: the app opens the next week from Thursday | In time for the weekend shopping |
| 25 | "May contain traces" does not filter, switchable | Would hide too much |
| 26 | The UI addresses the user with "du", dates and numbers are formatted as `de-DE` | Private household app |
| 27 | A household is created at the first request of a user who may use the app | Users without access leave no data |
| 28 | Settings: 1-14 dishes per week, 1-8 servings, at least as many proposals as dishes | Keeps week and list sensible |
| 29 | Amounts are kept per serving count as the source gives them. Other counts are interpolated, beyond the ends scaled from the closest one | HelloFresh rounds to packs (herbs: 10 g for 2, 3 and 4 persons) |
| 30 | An amount that does not lie between those of the fewest and most servings is a mistake of the source and is interpolated instead | HelloFresh has "450 pieces" of salmon for 3 persons |
| 31 | Allergens are the 14 of the EU; wheat, spelt etc. count as gluten, almonds etc. as nuts | Enough for a filter, errs on the safe side |
| 32 | "To taste" is an ingredient without an amount; unknown units keep the source's name | Nothing is guessed or lost |
| 33 | Files are served by signed links: pictures valid for 1-2 weeks and cached for a week, other files 1-2 hours. The key lies in the files folder | An `<img>` sends no token; a link that stays the same after restarts lets the browser cache pictures. A removed member can open known links until they expire |
| 34 | File names are ASCII letters, digits, `-`, `_` and `.` | No path can leave the recipe's folder |
| 35 | **Assumption, user to confirm:** a menu dish that redirects to another version is stored as that version's page shows it (name, picture, ingredients, allergens). Dishes leading to the same version share one recipe; the menu entry keeps the menu's dish id and address | The menu has no ingredients or steps; the kept id allows to decide otherwise later |
| 36 | The menu sync runs daily at 04:00 UTC and at a start if the last run is missing, unfinished or older than 12 hours | Deployments do not ask HelloFresh again and again, a new database still fills at once |
| 37 | A recipe page is read again after 7 days or when a file is missing; files are loaded when new, changed or missing | The update time is only known from the page |
| 38 | An empty or unreadable menu, or a page that lost its ingredients, steps or picture, keeps what is stored | A changed page format must not wipe data |
| 39 | A 403 or 429 ends the run, nothing is retried; 10 failures in a row end it too | Then the source refuses or its format has probably changed |
| 40 | The catalogue is only the seed file in `Adapters.Ingredients`, not in MongoDB. Recipes keep the source's names; the ingredient is looked up when needed | One truth: a corrected entry applies to all recipes at once, nothing to migrate |
| 41 | Every ingredient has a fixed id of its own | Pantry and diet profile refer to it, names can be corrected |
| 42 | "A/B" becomes two ingredients unless the catalogue knows the whole name. If one part is unknown, the name counts as unknown | Some names with a slash are one product; the diet filter must not miss a part |
| 43 | A mixture has the kind of its strictest part. A substitute must suit every diet the original suits | Errs on the safe side |
| 44 | The recipe list shows this week's menu only, each recipe once | Browsing all recipes comes with 7.2 |
| 45 | The recipe page offers 2, 3 and 4 servings and the household's default; the API sends the amounts of all of them | Switching needs no request and no logic in the UI |
| 46 | An unknown ingredient does not filter for "never eat" | It is a wish, not a safety rule; otherwise one entry would hide nearly every recipe while the catalogue is small |
| 47 | A tag "vegetarian" does not decide for a vegan household, the ingredients do. A recipe without ingredients and tag suits no diet | The tag says nothing about vegan; nothing known is not the same as suitable |
| 48 | "Traces" without naming any allergen counts for every allergy, if traces are switched on | Errs on the safe side |
| 49 | The list endpoint also gives the number of dishes the diet profile hides (UI: task 2.2); the page of a hidden recipe still opens | An empty list needs an explanation; a week planned before a change keeps working |
| 50 | The catalogue also holds the allergens of an ingredient, listed in doubt. The filter and the recipe page add them to the source's, never remove any; without source data a recipe stays filtered | HelloFresh does not declare what it expects at home, e.g. milk for butter |
| 51 | An ingredient the catalogue does not know filters the recipe as soon as the household has set an allergy | A missed allergen can harm someone, a hidden dish cannot |
| 52 | The main ingredient is the heaviest meat or fish from 50 g for 2 persons, otherwise the heaviest ingredient. A piece of meat or fish counts as 125 g, other pieces do not count. A meat or fish wish looks at it | HelloFresh has no tag for it; broth or bacon bits next to salmon make no meat dish |
| 53 | "Reduced calories" means at most 650 kcal per serving | 28 of 31 dishes with HelloFresh's tag are below, the others have up to 675; it also works for own recipes |
| 54 | Limits of variety hold for the picked dishes only | A limit on all proposals would drop dishes of the menu |
| 55 | "As many as the menu" counts the menu's entries. Other recipes take the places of dishes that are filtered or lead to the same recipe | The household sees as many as HelloFresh shows, as far as there are recipes |
| 56 | Besides the menu of the week, the dishes of the four menus before can be proposed (and own recipes once they exist, 7.3) | Fills the places of filtered dishes and a week whose menu is not synced yet |
| 57 | A plan stores a fingerprint of what it was computed from and is only computed again when that changes; a week that is over never is | The page does not change on reload, but a plan does not stay empty or unsuitable |
| 58 | Skipping a dish of an earlier week does not compute a planned week again | Its dishes may already be bought |
| 59 | What was cooked and proposed comes from the stored plans of the six weeks before; a dish not marked as skipped counts as cooked, also of this week when next week is planned | No second store until ratings need one (5.2) |
| 60 | Swapping has its own page with large cards and a filter per wish; the API says which wishes each alternative fulfils | About 90 dishes need room on a phone, and the UI does not judge recipes |
| 61 | A recipe opened from the week shows the servings planned for it. The choice of 1-8 servings per dish on the week is replaced by 146 | The amounts match what is cooked |
| 62 | **Assumption, user to confirm:** "A/B" puts the whole amount on each of the two ingredients | The source gives one amount for both (mostly 10 g herbs); rather a little too much than too little |
| 63 | Only spoons stay spoons on the list (half tablespoons, below one whole teaspoons); together with ml they become ml | "2 EL Mehl" says more than "30 ml Mehl" |
| 64 | Rounding up ignores up to 0.05 of a unit. Amounts in units we do not know are not rounded | Nobody buys another onion for that; an unknown unit may be divisible |
| 65 | g and ml of the same ingredient (oil, mayonnaise) stay side by side | No densities in the catalogue; these are mostly staples, whose amount hardly matters for shopping |
| 66 | A tick stores the amounts asked for at that time, and each tick is stored on its own | More servings need another purchase; two people shopping together do not undo each other's ticks |
| 67 | The text for copying is part of the shopping list's answer | Safari copies only right after a tap, without a request in between; it is there offline too |
| 68 | The first item ticked as "bought" makes all dishes of the week chosen; "have it" does not, taking the tick back changes nothing | The daily menu sync must not swap dishes after shopping |
| 69 | Copy and share are handled in plain JavaScript in the click on the button; without `navigator.share` there is no share button | A way through .NET could lose the tap that Safari asks for |
| 70 | The device keeps the two lists seen last and shows them without a connection, read only; signing out removes them | Shops with bad reception; ticking offline would need merging later |
| 71 | Dropped by 140: The server keeps per household and week what was handed to the Apple note; open items not handed over are sent, in the order of the page (staples last), without headings. Copy and share keep the staples heading | The note is shared, so what one phone sent the other must not send again |
| 72 | Dropped by 140: A merged amount that grew sends only the difference as a new line marked "zusätzlich"; a smaller amount or a removed item sends nothing | The note is only appended to; its lines then add up to what is needed |
| 73 | Dropped by 140: Lines count as sent with the tap; "send all again" asks first | The app cannot know whether the shortcut ran |
| 74 | Dropped by 140: Sending to the note makes all dishes of the week chosen, like the first "bought" | What stands in the note gets bought |
| 75 | Dropped by 140: The shortcut is called `Whats For Dinner Einkauf`, set up by hand on each iPhone with a guide in the app | A ready-made iCloud link needs a tested shortcut first |
| 76 | The list goes to REWE as a form the browser posts itself, in a new tab; the API delivers its content with the list | Basket and account belong to the user's browser; no script and no request in between that could lose the tap |
| 77 | Staples are not sent to REWE, the UI says so | They are probably at home; REWE leaves some of them out anyway |
| 78 | `Adapters.Rewe` words the names for REWE: a table for names it gets wrong, "Vegan" uninflected, no hyphens. The catalogue stays free of it | It is REWE's quirk; other shops will have others. Rather no product than a wrong one |
| 79 | Sending to REWE ticks nothing, but makes all dishes of the week chosen | The app cannot know what was ordered; what was sent is likely bought |
| 80 | An allergen type of HelloFresh we do not know keeps the known ones and marks the data as incomplete: the recipe page says so, and it is filtered for every allergy. If no type is known, there is no data | One new spelling must not hide what is declared, nor pass as harmless |
| 81 | Each stored recipe notes the parser version that read it. After a raise the next sync reads all pages again, also of earlier menus; files only if changed | A fixed parser repairs stored data by itself, also on the server |
| 82 | The invitation link is `{app}/join#<code>`; only the hash of the code is stored, at most 10 invitations are open at a time | The part behind "#" never reaches the server's logs; a copy of the database gives no invitation |
| 83 | Members are shown by the `given_name` of their token, stored with the household; without one as "Mitglied" | No other personal data is needed |
| 84 | A member can remove the others, not themselves. A household nobody belongs to is deleted; its weeks and ratings stay in the database, out of reach | One leaves by joining another household; an empty one would break the rule of one household per user |
| 85 | A `RecipeRecord` stores rating and favorite only; times cooked and the past weeks follow from the week plans (replaces "no second store" of 59). The recipe page shows the last three and can mark them as skipped | A skip corrects the history by itself, no job has to close weeks |
| 86 | Favorites can be proposed even if no recent menu has them. The scores of 2.3 stay: a favorite alone only fills free places, a favorite rated 4-5 goes before new dishes of the menu | What the household liked comes back without crowding out the menu |
| 87 | A dish of the current week rated 1-2 stays in the week | It is mostly rated after cooking it |
| 88 | The diet profile also hides favorites; rating 1-2 does not hide from browsing | As in decision "browsing hides it"; a rating is about proposals |
| 89 | A card has at most one badge: "Letztes Mal lecker" (rated 4-5), else, if never cooked, "Neu" or "Noch nie gekocht" | More would crowd the card; "Neu" already says it was never cooked |
| 90 | "Neu" comes from the tag `new` of the dish in the menu of this or a later week | The stored recipe is often another version of the dish without that tag (17 of 94 dishes in W53 have it in the menu) |
| 91 | A recipe can be blocked ("Nicht mehr vorschlagen"): never proposed, in no version, but found under "Alle" and plannable by hand. Blocked and favorite exclude each other | Wish of the household; a dish one disliked should not come back with the menu |
| 92 | Blocking keeps the dish of this week and takes it off the next, also if chosen | This week may be bought or cooked already |
| 93 | No badge "never cooked" and no such line on the recipe page (replaces that part of 89) | Most recipes were never cooked; no stars says enough |

| 91 | A `PantryItem` stores only what the household said: the last count and what was bought since. What dishes used is calculated each time from the week plans, week by week | Skipping a dish later gives its amount back by itself; no job has to close weeks |
| 92 | The catalogue holds a rough weight per ml (`gramsPerMl`) for every staple. The pantry compares spoons, ml and g with it; the shopping list still keeps g and ml side by side (65) | Recipes give oil in spoons and g, butter in spoons, packs are in g or ml. A deviation of a few percent does not matter with 20 % on top |
| 93 | "To taste" counts as half a teaspoon per dish for a staple | 445 of 468 recipes give salt and pepper that way; without a guess the app would never ask for them |
| 94 | All dishes of the week in which something was counted use it, also those cooked before | The app does not know the day of a dish; rather ask too early |
| 95 | "Still there" without an amount sets the estimate to what the planned dishes take plus a quarter of the pack | The question comes back with the next use, not at once |
| 96 | "2 pieces" or "2 packs" of a staple are two usual packs | That is how one counts bottles at home |
| 97 | What the pantry covers is not on the list. A staple the household called empty stands in its aisle as "Vorratskauf" with the amount of its pack, also for REWE (narrows 77); one that may not be enough stays under "Hast du wahrscheinlich" with "Noch genug da?" | Only what the household said leads to a purchase, an estimate only to a question |
| 98 | A staple ticked as "bought" adds its pack, several if the week needs more; "have it" adds enough for the planned dishes (95). Taking the tick back takes it out again | The pantry fills itself while shopping |
| 99 | A ticked staple stays ticked unless it is marked as empty afterwards | Then it has to be bought again |
| 100 | Other ingredients ticked as "bought" do not go into the pantry | They are bought for the dishes of the week and used up with them |
| 101 | This week's dishes take from the pantry before next week's | Two lists must not count on the same rest |
| 102 | The list of a week that is over leaves out the pantry | What was there then is not known any more |
| 103 | The pantry only decides between equally good dishes when a plan is computed; a change of it does not compute a plan again | The page does not change on reload |
| 104 | "Hab ich" on a recipe says there is enough for this dish and the planned ones, with the reserve of 95 if there is a usual pack or a count. For any ingredient, not only staples | Nobody weighs the rice to tick it off |
| 105 | Only a staple is remembered as empty; anything else marked as empty leaves the pantry. "Entfernen" forgets an empty staple | An empty staple is a reason to buy it, an empty pack of mince is not |
| 106 | Without a usual pack, a quarter of the last count is little | There is nothing else to compare with |
| 107 | A later week raises the question "Noch genug da?" only if one of its dishes needs the item | What is used up as planned needs no question |
| 108 | Estimates are shown rounded with "ca.", counted amounts as entered | They must not look more exact than they are |
| 109 | The pantry takes g, kg, ml, l, pieces and packs, no spoons | That is what one reads off at home |
| 110 | The archive sync is started and stopped on the admin page only; a restart of the sync process resumes a running one. Each start reads the sitemap again, then only what is new, changed (`lastmod`), failed or read by an older parser | It needs about 40 GB and the server's disk is unverified |
| 111 | It works in parts of 5 minutes, newest recipes first, each part queueing the next, in the same single worker as the menu sync and through the same source | One request per second over both; a menu sync waits a few minutes, not days |
| 112 | It stops when less than `Archive:KeepFreeGigabytes` (5) is free on the disk of the files, on a 403 or 429, or after 10 failures in a row | A full disk would also stop the database |
| 113 | A recipe already stored in the current version with all its files is not asked for again | Menu recipes are not loaded twice |
| 114 | "Alle" searches name, headline and ingredient names (every word), name matches first, then by name, 24 per page. Categories are HelloFresh's collections and labelled tags (without "Neu") and the cuisines, counted after the diet profile | As on HelloFresh's recipe pages; there is no popularity to sort by |
| 115 | Browsing leaves out recipes without ingredients, steps or picture and lists a name once, the household's own first | The archive has empty old recipes and many variants of a dish |
| 116 | The recipes of the source are kept in memory for 10 minutes | Filtering about 12,000 recipes by diet needs their content; new ones may show a bit late |
| 117 | An own recipe has name, subtitle, photo, amounts for one number of servings (others are scaled), time, kcal, diet, ingredients, steps and allergens; only the name is required. It is proposed with photo, ingredients and steps | Quick to start, proposals need a complete dish |
| 118 | Allergens of an own recipe count as given only if the household says it states them; else it is filtered for a household with an allergy | Nothing ticked must not mean "contains nothing" |
| 119 | Photos: JPEG, PNG or WebP, told by their content, at most 8 MB; the app scales them to 1600 px first. At most 500 own recipes per household | The browser's scaling drops the place a photo was taken; the disk is limited |
| 120 | Own recipes are changed and deleted by every member; a deleted one disappears from all weeks. Their ingredient names are not in the admin's list of unknown names | Visible to the household only |
| 121 | An own recipe counts as proposed only when it was a dish of a week, not when it was only offered to swap to (narrows 59) | Otherwise one that is offered every week is never due |
| 122 | Look: radish pink for actions and the current page, leaf green for "done" and "at home", amber for hints, dark aubergine text on near-white. Colours, radii and shadows are variables at the top of `app.css` | Fresh and healthy without HelloFresh's green or REWE's red; the food pictures stay the strongest colour |
| 123 | The icon is a radish whose slice is a plate. Own line icons are in `Icon.razor`; fonts are those of the system | Works offline and needs no package |
| 124 | Recipe lists on the phone show one large picture, then two pairs; a week's dishes and the swap page show large cards | A menu has about 100 dishes: large pictures, but still quick to look through |
| 125 | Replaced by 195: In the shopping list a round check on the left means "Gekauft", "Hab ich" stays a button; how sending works is explained below the list | One thumb while shopping |
| 126 | From 60rem width the navigation moves to the top and a recipe has two columns | Usable on a Mac |
| 127 | An on/off setting is a toggle button ("An"/"Aus", several of a kind as chips with a check) instead of a check box, also in a form that has its own save button | Large to tap, same look as the other yes or no |
| 128 | The main menu only shows to a signed-in premium user or admin | Signed out or without access, there is nothing to navigate to |
| 129 | What the sync jobs log also shows on the job's page in Hangfire (Hangfire.Console); only our own log lines | See why a run stopped without access to the server |
| 130 | A sync run with a problem (refused, failed, disk full, single dishes failed) is a failed job in Hangfire, with the reason; no automatic retry | "Succeeded" hid that something went wrong |
| 131 | The user has HelloFresh's permission (their statement, 2026-12-24). The jobs of both stages run at home (`deploy/home`), the server only queues them; database through SSH, files by `rsync` | HelloFresh refuses the server with 403 and will not change their site |
| 132 | The sync at home connects to the database directly, stores files through the app's upload API (`Upload__Key`, https) and runs the pipeline's `latest` image, updated by cron. Replaces the SSH tunnel and `rsync` of 131 | No keys on the server, no second copy of the files; same code on both sides. The user accepts an unencrypted database connection |
| 133 | The server's container runs the app only; the sync is a container of its own. No `Sync__Enabled` switch any more. Replaces "same container" of 3 | One place for the jobs, nothing to set per machine |
| 134 | The sync container is a service of `docker-compose.yml` on the server and stores files through the upload API (`UPLOAD_URL`). `deploy/home` is removed; replaces the sync at home of 131 and 132 | One compose file, released with the app |
| 135 | The sync on the server goes out through a NordVPN container (Gluetun, OpenVPN), always with an exit in Germany, whose network it shares | HelloFresh refuses the server's address |
| 136 | The wishes of a week open from a button beside the week switch, which shows only their number | A row of their own took too much room on a phone |
| 138 | Dropped by 140: The note gets one checklist item per line: the shortcut splits the text and uses "Append Checklist Item". The only heading, "Whats For Dinner", is typed once into the note by the household | The list is ticked off in Notes; a heading sent by the app would repeat with every send |
| 139 | Dishes are chosen in the recipes ("Woche" tab for one week; "Diese Woche"/"Nächste Woche" on all other cards and the recipe page). The swap page and "Tauschen"/"Auslassen" are gone (replaces 60); "Entfernen" leaves a free place and can be undone | One way to fill a week instead of two odd ones |
| 140 | The "Woche" tab shows the week's proposals instead of the plain menu (replaces 44), in an order that choosing does not change | The setting for the number of proposals and the wishes apply there; cards must not jump under the finger |
| 146 | Servings are set in the profile only, the week has no choice per dish. Open weeks follow it, past weeks keep theirs | Requested by the user |
| 141 | A chosen recipe stays even if it is incomplete, shares its name with another or is rated 1-2. Only the diet profile removes it | The household picked it on purpose |
| 142 | A rated recipe shows its stars instead of a badge (replaces "Letztes Mal lecker" of 89) | Says more in the same room |
| 143 | "Have it" on a recipe or the list puts a full pack into the pantry (changes 95, 98 and 104). "Reicht noch" in the pantry still sets the estimate of 95. Oil and white wine vinegar count as 750 ml bottles | "140 ml vinegar" looked made up; a bottle is what stands at home |
| 144 | Every recipe gets a PDF of our own in the layout of HelloFresh's cards (app logo, two landscape pages: picture and ingredients; amounts for 2-4, nutrition, steps with pictures). HelloFresh's cards are not used: some recipes have none, and all look alike this way. The sync makes it when it stores a recipe; the archive sync also makes missing ones without reading the page again; a household's recipe on saving. The booklet (QuestPDF, community licence) is a cover plus these files, merged with PDFsharp, blank pages for printing on both sides | No layout work on a download |
| 145 | It is opened by a signed link like the recipe files (33), shown in the browser with a file name | The installed app cannot send a token with a download |
| 140 | Apple Notes is removed: button, shortcut guide, stored sent lines. The list is copied or shared by hand. Replaces 17, 71 to 75 and 138 | The user finds the shortcut way too clumsy |
| 147 | The menu sync reads only the next two weeks, not the current one. A recipe page that does not exist yet (404) is no failure and does not count to the limit of 39 | More is not needed; menus name dishes before their pages are published |
| 148 | Replaced by 196: "the next week starts" means the day it can be planned (Thursday, 24); the reminder comes daily at 17:00 until it is looked at | In time to pick dishes before the weekend shopping |
| 149 | A week counts as looked at for the whole household, per device no difference | One person picking the dishes is enough |
| 150 | Reminders are Web Push with our own VAPID keys, sent by the sync process; the message carries codes, the service worker holds the German texts | No third service; texts stay in the UI (10) |
| 151 | Only addresses of the push services of Apple, Google, Mozilla and Microsoft are accepted | The server posts to what the client sends |
| 152 | Wishes (gear) and the PDF (download) of the week are icon buttons at the top right that open a menu (replaces the button of 136). The week has no button "Gerichte auswählen" any more: the way there is "Rezepte" in the navigation or a free place | The dishes should come first, not three rows of controls |
| 154 | "Rezepte" has one row of lists: this week, next week, all, favourites, own. Wishes of a week, categories and cuisines are in the menu of a filter button at the top right, which counts what is chosen (changes the "Woche" tab of 139 and 140) | Three rows of controls pushed the recipes off the screen |
| 155 | The week page offers to turn reminders on until the device has them or the offer is declined; the system dialog opens with the tap on its button | iOS shows the dialog only after a tap; nobody has to find the profile |
| 156 | A recipe opened from a week (its plan or its proposals) has arrows in the picture, also a swipe over it and arrow keys, to the other recipes of that list; its page shows only that week's button. From other lists: no arrows, both weeks. "Back" leads to the list, not through the pages turned | Choosing for a week means comparing its recipes, with pictures and details |
| 157 | Only the picture turns, like paper that rolls up from its lower right corner; the text below fades out and in (`js/book.js`: clipped picture, back of the paper drawn on a canvas). The recipes before and after are loaded with the page. Without motion if the device asks for less | Turning must not wait for the network |
| 158 | The recipe page shows the picture uncropped as in the lists (square on a phone), as large as the window allows with name and week buttons still visible; time and calories stand beside the name | The dish decides, the rest comes on scrolling |
| 159 | "x/y Zutaten da" stands with time and calories on cards and the recipe page, also as 0/y. Counted are the ingredients that can be ticked off. No filter | The user wants to see cheap dishes at a glance |
| 160 | An ingredient counts as at home, also for "Hab ich", only if there is as much as the dish needs; to taste or in a unit that cannot be compared, some is enough. What other planned dishes need is not subtracted | 50 g of flour do not help with 300 g |
| 161 | Lists of recipes are sorted in the filter menu: ingredients at home (most there, then fewest missing), quickest, fewest calories. The wish "reduced calories" and the category "Kalorien im Blick" are gone; stored wishes are ignored | Sorting by calories says more than a fixed line at 650 kcal |
| 162 | The catalogue marks about 50 ingredients as "basic": they keep long and are frequent in 912 synced recipes. The pantry page has a second view "Grundvorrat": missing ones by aisle with copy and REWE, the rest folded away. The household can say "Nicht nötig" per ingredient | A new household can buy a base stock in one go |
| 163 | A basic goes into the pantry with its pack when ticked, also if it is no staple, and is remembered as empty (changes 100 and 105). On the list it stays ticked | What is left of a pack of rice or a bag of onions counts for later weeks |
| 164 | The shopping list offers basics the pantry knows that are empty or low under "Vorrat auffüllen"; "Dazu" puts one on the list as "Vorratskauf" | Nothing lands on the list unasked |
| 165 | REWE gets garlic as "Zehen" | A bare number would be bulbs |
| 166 | The archive holds the recipes HelloFresh made in the last 24 months (the start of their id is the time) | Enough to choose from; older pages are many and often repeats |
| 167 | While the app is away (502, 503, 504, no connection) the sync asks again for up to 3 minutes | A deployment must not end the archive sync |
| 168 | A dish is the same name (without "doppelt", "Große Portion") with at least 80 % the same ingredient names. The search shows one: own, else rated or marked, else newest. The week's proposals show a name once | Many versions of one dish; the step texts are rewritten too often to compare |
| 169 | No version is deleted. If a page read again has less than 80 % the same ingredients, it is stored as a new recipe and the old one stays | Ratings belong to what was cooked |
| 170 | **Assumption, user to confirm:** HelloFresh's spice mixes are mixed at home: the recipe page shows their parts, and the parts, not a substitute, go to pantry and shopping list. A mix the list does not know keeps its substitute | Requested by the user |
| 171 | What is in a mix comes from the README of `Schischu/hello_fresh_gewuerze` (GPL-3.0), a git submodule read at build time. A daily GitHub action moves it to the latest commit if the tests pass, and the commit to `main` builds | New mixes arrive by themselves. Azure Pipelines cannot be triggered by a repository of others |
| 172 | Mixes show their parts without amounts, the parts count as "to taste" on the list and in the pantry | The list has none and the user wants no guesses |
| 173 | A spice hardly anybody has (`rare`) is put on the list unless the pantry knows it; other spices stay under "Hast du wahrscheinlich" | Mango powder is not at home just because it is a staple |
| 174 | The ingredient filter stands in the filter menu and in the address, so it holds for every list. It knows single ingredients and groups of the catalogue (`groups`, such as "Hackfleisch"); several chosen ones must all be in the dish | A text search for "Hack" misses "Hähnchenhack" or finds chopped tomatoes |
| 175 | The ingredients looked for last (8) are stored on the device | No settings to share; each one looks for their own |
| 176 | The app scales pictures to 400, 640 and 960 px (WebP, quality 85) when first asked and keeps them beside the original; the browser chooses by size and screen. The recipe page shows the original | Much less to download without visible loss; nothing to migrate or sync |
| 177 | Until a picture is there, a blurred preview shows: on cards a 24 px WebP sent along with the list as a data URL, on the recipe page the 400 px picture | No extra request per card, about 300 bytes each |
| 178 | A picture that fails to load is asked for up to three more times, and again when the device is online | Mobile connections and deployments break off requests |
| 179 | "Alle" loads the next 24 recipes when the end comes near. Favorites and the weeks load all pictures at once, those further down with low priority | Asked for by the user: the own picks are there completely, the large list only as far as looked at |
| 180 | Every page links to `/imprint` and `/privacy` at its end; both open without signing in. No cookie banner: the app stores only what the used functions need | Required by law (§ 5 DDG, Art. 13 GDPR); without tracking there is nothing to ask for |
| 181 | The operator's address comes from the variable groups, not from the repo | The repo is public and its history permanent |
| 182 | The profile says that saving allergies is consent to store them | They are health data (Art. 9 GDPR) |
| 183 | Staying signed in: Without "Stay signed in" at the identity provider the id token carries `session_only`; the app then keeps the sign-in in `sessionStorage`, so it ends with the tab | Decided by the user (checkbox) |
| 184 | The top bar stays at the top and is opaque; name, admin link and sign-out are in a user menu there | iOS blurs the top of the installed app without such a bar; less crowded on small screens |
| 185 | The recipe page has a download button for the PDF of this recipe beside the favorite; it replaces the link below the steps | One place for it |
| 186 | Ingredient pictures are stored once for all recipes (folder of its own) | The same ingredient is in many recipes |
| 187 | "Zu Hause" and "Grundvorrat" look and work the same: tiles with the ingredient's picture, grouped by aisle. A round sign shows that it is there; one tap adds a full pack or says "Reicht noch", a tap on the green check says "Nichts mehr" | Seen at a glance, no typing |
| 188 | A tap on a tile opens a sheet: less or more (a piece, else a quarter pack), "Volle Packung", "Halbe", "Nichts mehr". There is no number input any more | Typing amounts was tedious |
| 189 | In a recipe the ingredient's picture is "Hab ich", with an empty circle that becomes a check; the text button is gone. Its picture is the recipe's own, else one for the same name | Room for the picture and the name |
| 190 | Inter (text) and Nunito (headings) are served by the app itself, as variable fonts (OFL). The PDF embeds fixed weights made from them with fonttools (`varLib.instancer`), because QuestPDF draws no bold from a variable font | Same look on every phone, nothing is loaded from Google |
| 191 | The pantry has a third view "Gewürzregal": HelloFresh's mixes with their parts (or what is bought instead), then every single spice, each with the number of recipes that take it, the most used first. Mixes that no recipe takes are not shown. Spices stay in "Zu Hause" and "Grundvorrat" as well | Spices are many and are looked for differently |
| 192 | A PDF is shown by the app itself on every system (PDF.js, served by the app), with a back button and the share sheet or a download | iOS opens it in the only window of the installed app, without a way back; the same everywhere (decided by the user) |
| 193 | The trial starts with the first use of the app (not with the account) and shows no hint. The admin learns of new accounts from the mail copy of the identity provider and grants or deletes them there; no push | Decided by the user |
| 194 | An ingredient without an amount for a number of servings is left out there if another one has an amount for it and none for the same servings as the first. Without such a replacement its amount is calculated | HelloFresh swaps packs by servings (cream 13 % for 2, cream for 3 and 4) and gives 0 for the other; a 0 without replacement is a gap, such as noodles for 3 |
| 195 | The next week can always be planned; it becomes this week on Monday. | Decided by the user |
| 196 | The reminder is about the next week only, daily from Monday until someone looks at it | Decided by the user |
| 195 | The shopping list looks like the pantry: tiles with the ingredient's picture, grouped by aisle. A tap on a tile ticks it off or opens it again; "Hab ich" is gone. A tick under "Hast du wahrscheinlich" counts as "have it", every other one as "bought" (68, 98, 143 stay) | Requested by the user: only tick off |
| 196 | All raw potatoes are one ingredient "Kartoffeln", Amchur is "Mangopulver". The removed ids are not reused; what the pantry and ticks stored under them is ignored | Requested by the user: one entry per thing to buy. The recipe still names the sort |
| 197 | Also one ingredient each: Grana Padano and Italian hard cheese, Feta and Hirtenkäse, almonds plain and roasted (with the peanut allergen of the roasted ones), Kirschtomaten in tins, Reibekäse and Gratinkäse, Fladenbrot sizes, black and Kalamata olives, Rumpsteak and Striploin, pork fillet and medaillons | Same thing in the trolley (requested by the user) |
| 198 | **Assumption, user to confirm:** every ingredient has a usual pack, and `gramsPerPiece` where recipes mix pieces and weight. The shopping list and the pantry use the unit of the pack; spoons stay spoons, g and ml are summed only where a density is known (changes 65) | One unit per ingredient. Pack sizes and weights are rough estimates |
| 199 | A household can merge one ingredient into another (pantry: tap a tile, "Zusammenlegen mit …") and split them again in the profile. Shopping list and pantry then know only the target; recipes keep their names; diet filtering keeps the catalogue's ingredients. What is at home of the source is added to the target and stays there after splitting. A warning names allergens or a diet the target adds | Requested by the user; a personal choice, so not in the shared catalogue |
| 200 | A household adds its own basics: each aisle in "Grundvorrat" ends with a dashed "+" tile that searches all sold ingredients with a pack. "Brauchen wir nicht" removes an added one again. The catalogue gains Hafermilch, Sojamilch and Mandelmilch | Households keep different things at home |
| 201 | "Zu Hause" and "Grundvorrat" open the same sheet, with "Zusammenlegen mit …". It has no "Brauchen wir nicht" and no "Aus dem Vorrat entfernen", and the Grundvorrat has no folded list of dismissed ones; those come back through "+". The Gewürzregal has no such button either | One sheet, fewer buttons |
| 202 | "Preisvergleich anstellen" on the shopping page has the sync process search the shops for the open items, 2 s between requests; a price is kept for 24 hours | Only what is needed is asked for, and the API never calls a shop |
| 203 | A product counts if its name ends with the ingredient and the shop files it in a fitting aisle; of those the one that costs least for the needed amount. Loose goods get their portion from the price per kg | No price is better than a wrong one: the search offers lemonade for a lemon |
| 204 | The Edeka shop's address is fixed in `Adapters.Edeka` | The user's wish for now; that the public repo shows the area is accepted |
| 205 | Aldi's refusal is not bypassed: the app poses neither as a browser nor as `curl` and does not drop its `User-Agent` for Aldi. The same holds for the server, a Mac at home and calls to try things out | Aldi Süd answers the app's own name with 403 (2026-12-29); access is for Aldi to allow |
| 206 | The sync sends no `User-Agent`, neither to HelloFresh nor to Edeka. Aldi is the exception (207) | The user's wish; both answer without it (2026-12-30, from a Mac at home) |
| 207 | Aldi is wired into the sync and sends `WhatsForDinner/1.0`, unlike HelloFresh and Edeka (206). While Aldi answers 403 the app shows that Aldi did not answer | It shall work as soon as Aldi allows it; the user asks them |

## Plan

The household's iPhones run iOS 27.

Models: always the latest version. **Opus** for rules that everything rests on or where mistakes hurt, **Sonnet** for
normal features, **Haiku** for small or mechanical work. Each task is one commit with tests.

Start with M0 and M1: every other feature needs a household and real recipes, and real data shows early whether amounts
can be merged. M0 to M3 are the MVP.

### M0 Foundation

| Task | Content | Model |
|---|---|---|
| 0.1 | German UI texts, `lang="de"`, error codes instead of texts in the domain | Sonnet |
| 0.2 | App shell with bottom navigation: Woche, Rezepte, Einkauf, Vorrat, Profil | Haiku |
| 0.3 | `Household`, created at the first sign-in; all endpoints scoped to it | Sonnet |

### M1 Recipes

| Task | Content | Model |
|---|---|---|
| 1.1 | `Recipe`, amounts, units, scaling to servings | Opus |
| 1.2 | `IRecipeFiles`: volume, configuration, signed links | Sonnet |
| 1.3 | `Adapters.HelloFresh`: parse weekly menu and recipe page | Sonnet |
| 1.4 | Sync job for weekly menus: throttled, resumable, only changes; replaces the Hello World example | Sonnet |
| 1.5 | `Ingredient` catalogue: aliases, splitting, unknown names in the admin page | Opus |
| 1.6 | Classify the synced ingredient names into the seed file, with allergens as in the README; spot check by Sonnet (done) | Haiku |
| 1.7 | Recipe list and recipe page | Sonnet |

Done when the current menu is browsable on a phone.

### M2 Week

| Task | Content | Model |
|---|---|---|
| 2.1 | Diet profile and filter | Opus |
| 2.2 | Profile page | Haiku |
| 2.3 | Proposals: score, mix, variety | Opus |
| 2.4 | `WeekPlan`: use cases, storage, endpoints | Sonnet |
| 2.5 | Week page: picked dishes, swap, mix of this week | Sonnet |

Done when an untouched week shows N suitable dishes.

### M3 Shopping list (MVP)

| Task | Content | Model |
|---|---|---|
| 3.1 | Merge amounts, round, substitutes | Opus |
| 3.2 | List page by aisle, tick "bought" and "have it" | Sonnet |
| 3.3 | Copy button and share button | Haiku |
| 3.4 | Last list readable without a connection | Sonnet |

Done when the household has shopped one real week with it.

### M4 Handover

| Task | Content | Model |
|---|---|---|
| 4.1 | Dropped: test of the Apple shortcut (decision 140) | – |
| 4.2 | Built and removed again: button for Apple Notes (decision 140) | – |
| 4.3 | Test the REWE form with a whole week, signed in, on a phone; check the terms of use | Opus |
| 4.4 | REWE button. Built before the signed-in and phone test of 4.3 | Sonnet |

### M5 Household and feedback

| Task | Content | Model |
|---|---|---|
| 5.1 | Invite, join, remove | Sonnet |
| 5.2 | Rating, favorites, cooked and skipped (`RecipeRecord`) | Sonnet |
| 5.3 | Badges | Haiku |

### M6 Pantry

| Task | Content | Model |
|---|---|---|
| 6.1 | `PantryItem`: estimate, reserve, consume, "still there?" | Opus |
| 6.2 | Close past weeks, consider the pantry in the list | Sonnet |
| 6.3 | Pantry page, tick off from a recipe | Sonnet |

### M7 More recipes

| Task | Content | Model |
|---|---|---|
| 7.1 | Archive sync, runs for days in the background | Sonnet |
| 7.2 | Browse by category, search | Sonnet |
| 7.3 | Own recipes with photo | Sonnet |

### M8 Design

| Task | Content | Model |
|---|---|---|
| 8.1 | Look: healthy, tasty, tidy, large pictures, mobile first; own icons | Opus |
| 8.2 | Apply it to all pages | Sonnet |

Can move to any place after M3, the UI holds no logic.

### M9 Prices

| Task | Content | Model |
|---|---|---|
| 9.1 | Decide how to get prices | Opus |
| 9.2 | REWE, then Aldi Süd, then Edeka, one task each | Sonnet |
| 9.3 | Comparison, cost of the week separate from stock-up | Sonnet |

## Open points

Price comparison (202-205):

- Edeka only. Not tried signed in or on the server.
- Not checked whether the shop answers through the VPN container.
- REWE: prices come only after choosing a market, and `robots.txt` disallows the search. Not built.
- Aldi Süd: answers 403 (205, 207). The user asks Aldi for permission. The mapping was made from one saved answer
  (milk); the categories of other aisles are guessed.
- Choosing the market in the app; until then it is fixed in the code (204).
- Matching is by name and aisle; some ingredients find nothing ("Hartkäse") or a product that does not fit. The user
  cannot correct a product yet.

Pantry tiles (187-189):

- Not tried signed in, only as a static page at 375px.
- An ingredient has a picture only if a synced recipe shows one; else a sign for its aisle stands in.

Imprint and privacy (180-182):

- The privacy text was written from the code, not by a generator or a lawyer. Change it with every new service or stored value.
- Whoever saved allergies before did so without the note on consent.
- There is no way to delete account and household in the app; it is done by hand on request.

Picture sizes:

- Not tried signed in or on an iPhone; sizes, preview and retry were tried on a local page. Whether half-loaded pictures are gone shows only on the phones.

Ingredient filter (174-175):

- Not tried signed in, only its layout as a static page.
- A new ingredient belongs to a group only if the seed file says so. Meat substitutes are in no group.
- An ingredient the catalogue does not know is not found by the filter.

Spice mixes (170-173):

- The recipe page was not tried signed in, only its layout as a static page.
- The names in the steps of a recipe do not open the mix; the ingredient list does.
- "Hello Provence" and "Hello Fajita" are not in the list and are still bought as a substitute.
- Whether the action's commit starts the Azure pipeline was not tried. GitHub pauses scheduled actions of a public repo after 60 days without activity.

Maybe later (only if the user asks):

- Send the shopping list into the shared Apple note as a checklist, under one heading "Whats For Dinner", in the order of
  the page. The first try with a shortcut set up by hand was too clumsy (decision 140). Findings: "Apple Notes" below.

Test of the REWE button (task 4.3, needs the user; so far tested as a guest on a desktop, in the same tab):

1. Tap "An REWE senden" in the browser on the Mac: does REWE open in a new tab with the list?
2. Signed in at REWE before: are you still signed in, with market and the basket filled before?
3. In the installed PWA on both iPhones: does REWE open with the list, can you sign in there, and get back to the app?
4. "Alle Zutaten in den Warenkorb": do products and amounts arrive in the basket?
5. Which products of a real week were wrong? They go into the table of `ReweWording`.

Technical:

- Reminders: the key pairs are missing in both variable groups; until then there are none. Not tried on an iPhone, no
  message was sent through a real push service yet.
- The PDF booklet was not printed or tried on an iPhone.
- An app left open does not reload the list when it comes to the front again; sending from it can repeat lines the other
  phone sent meanwhile.
- The archive sync (7.1) has only read a few recipes. Check the server's free disk space, then start it on the admin
  page; duration and size are estimates.
- Many recipes carry no collections; browsing by category misses them, search finds them. Deriving categories from
  ingredients is not built.
- Browsing speed with the whole archive is not measured.
- Archive recipes are not proposed for a week, only the menus of the last weeks are (56).
- Room needed on the server for files: recipe PDFs (under 1 MB each), main images about 3 GB, step images more (not
  measured).
- The files volume is not backed up. It holds the photos of own recipes (7.3), which cannot be synced again.
- Invitations (5.1) were not tried with the real identity provider or on an iPhone. A link tapped there opens in Safari,
  not in the installed PWA; who joins there is a member in the PWA too, but signs in twice.
- "Neu" appears from the first menu sync after 5.3 on.
- To confirm: most menu dishes lead to another version of the dish (see Findings), which is stored instead (decision 35;
  for some with Thermomix steps or double meat). Alternatives: only dishes with a page of their own, or another public
  source for the menu's version.
- HelloFresh's texts and photos are protected by copyright; showing them to other users is a legal risk.
- `gramsPerMl` and the usual packs in the catalogue are general knowledge, not measured.
- The pantry's guesses (20 % more than the recipe, a quarter pack, half a teaspoon for "to taste") were not checked over
  real weeks. All three are constants in `Stock`.
- Leftovers of bought ingredients that are neither staples nor basics enter the pantry only by hand or from a recipe.
- Basics: pack sizes and the choice of ingredients are a first guess. Fresh ones (onions, carrots, potatoes, milk) are
  only used up by the dishes; spoilage is not considered, mark them as empty then.
- The list says "Knoblauch: 8 Stück" for cloves. The catalogue has no pieces per bulb.
- Step texts are HelloFresh's and name amounts as "2 EL [3 EL | 4 EL]" for 2, 3 and 4 persons; they do not follow the
  servings switch.
- Every new ingredient name hides its dishes from households with an allergy or diet until it is in the catalogue.
- Meat and fish wishes and the main ingredient: different cuts (chicken breast, sliced chicken) count as different
  main ingredients; the catalogue has no group for them.
- Until something is ticked as bought, the dishes that were not chosen can change while the menu is still syncing or
  after a change of the ingredient catalogue, and the shopping list with them.
- Names in `ReweWording` are those of HelloFresh and of the catalogue so far. When the catalogue renames an ingredient, check its
  entry there. Plain words of the shop work best as names in the catalogue ("Rinderhackfleisch", "Rosmarin").
- HelloFresh's spice mixes without a substitute in the catalogue get a wrong product at REWE.
- Own recipes (7.3) were not tried on an iPhone (camera, HEIC photos). The "Eigene" tab shows all of them, also those
  the diet profile hides elsewhere. An ingredient the catalogue does not know ends up at the end of the shopping list.
- The week page shows the open weeks only. Past dishes are marked as skipped on the recipe page, not week by week.
- The catalogue's allergens are judged by product type and HelloFresh's declarations per ingredient, not checked against
  shop products.
- A recipe that no stored menu names any more is not read again after a new parser version; its allergens stay as
  they are.
- A new allergen type of HelloFresh shows only as "incomplete" on the recipe page; nothing reports it to the admin.
- Grana Padano is made with animal rennet but counts as vegetarian (`OtherAnimal`). To confirm.
- The look was checked in Chrome only, not on an iPhone (rounded system font, icon on the home screen, safe areas).
- HelloFresh answers the server with 403 (2026-12-24). The sync runs on the server again, so it is refused. Through the NordVPN (Gluetun) container on lapver, the menu page and the sitemap answer 200 (2026-12-24). The server's sync now goes through such a container (135). Data from a run at home the same day is stored for both stages.
- The database ports 6000 and 6001 are open to the internet without TLS.

## Findings

### HelloFresh menu and categories (checked 2026-12-24, public pages, not signed in)

- Weekly menu: `https://www.hellofresh.de/menus/<year>-W<week>`, data in `__NEXT_DATA__` (`courses`).

  | Week | 2026-W45 | W49 | W52 | W53 | 2027-W01 | W02 | W04 |
  |---|---|---|---|---|---|---|---|
  | Dishes | 89 | 100 | 74 | 94 | 94 | 106 | 107 |

  HelloFresh advertises "over 30".
- W53: 94 different dishes, 15 tagged vegetarian, 5 vegan. A vegan household needs the archive soon.
- Only 14 of these 94 are in the recipe sitemap. The three others checked had a complete recipe page with PDF card.
- Tags: diet, "Family", "High Protein", "Low Carb", "Kalorien im Blick" (reduced calories), "Schnell", "Neu",
  "One-Pot-Gericht", dish type (`pasta-noodles`, `soup-stew`, `dinner-bowls`, `handhelds`). None for meat or fish;
  this has to come from the ingredients.
- Browsing (`/recipes`): 55 collections in one flat list. By diet (vegetarian, vegan, low carb, gluten-free, ...), dish
  (pasta, soup, burger, pizza, salad, ...), cuisine (about 25), main ingredient (meat, fish, tofu, pumpkin, cheese),
  appliance and occasion. Below some of them one level by ingredient, e.g. `fleisch-rezepte/hackfleisch`.
- Many recipe pages carry their collections (`recipeCollectionTags`; 9 of 14 archive pages). Rules on ingredients and
  cuisine fill the gaps.
- W53, all 94 addresses asked: only 12 answer themselves. 80 redirect (301) to a recipe with another id, 2 to another
  address of the same id. The target is the version HelloFresh marks as canonical, e.g. a Thermomix or double-protein
  one. The menu itself holds no ingredients, steps or allergens. This replaces the check of three pages above.
- A week without a menu answers 200 with no dishes.
- Not checked: order of the dishes for a customer, menu after signing in.

### HelloFresh recipes (checked 2026-12-23 and 2026-12-24, small samples)

- List: `https://www.hellofresh.de/sitemap_recipe_pages.xml`, about 13,200 URLs with `lastmod`, about 12,300 without
  `/recipes/market/` (no recipe data in the sample). About 10,200 different names: many variants of one dish.
- Recipe page: JSON in `<script id="__NEXT_DATA__">` (`props.pageProps.ssrPayload.recipe`), also `application/ld+json`
  of type `Recipe`. Unofficial, the format can change at any time.
- Content: name, headline, description, main image, ingredients with amounts per yield (mostly 2, 3 and 4 persons, old
  ones only 2), ingredient images, allergens, steps (mostly with images), nutrition, times, difficulty, cuisine, tags,
  utensils, rating. In the embedded JSON `prepTime` was longer than `totalTime`.
- Ingredients: `shipped: false` marks what HelloFresh expects at home (oil, salt, sugar, water, but also butter and
  honey). Units: g, ml, Stück, Esslöffel, Teelöffel, Packung, Zweig, "nach Geschmack" (amount 0).
- Amounts (30 pages, 29 with ingredients): all had 2, 3 and 4 persons, not proportional. 2 of the 29 had a wrong amount
  for 3 persons (450 pieces instead of 3, 5.5 packs instead of 1.5). One unit per ingredient across all yields.
  Fractions carry float noise (`0.30000001192092896`).
- Allergens: the flag `tracesOf` separates traces; without the flag it is none. 5 of the 30 pages listed wheat but
  not gluten. `maycontaintracesofallergens` is a general warning, once without naming any allergen.
- Allergens of ingredients expected at home can be missing (89 synced menu recipes, 2026-12-24): of 28 with "Butter", 11
  have allergen data that does not list milk as contained; of 7 with "Milch" 6. 17 of the 89 have no allergen data.
- Fields can be missing altogether (`cardLink`, `updatedAt`). `totalTime` was 0 in 4 of the 30, `prepTime` in one.
- Step texts are HTML (`p`, `span`, `br`), also in `instructionsMarkdown`.
- Quality of 14 random archive pages: 7 without PDF card, 1 without ingredients and steps, some without tags.
- PDF card: `cardLink`, `https://www.hellofresh.de/recipecards/card/<id>-de-DE.pdf` (other names occur), 2.4 MB in the
  one checked.
- Images: `https://img.hellofresh.com/f_auto,q_auto,w_<width>/hellofresh_s3<imagePath>`, about 215 KB at width 1200.
- At one request per second a weekly menu takes about 15 minutes, all archive pages 3.5 hours, with all files more than
  a day (estimate).
- `robots.txt` blocks neither recipe nor menu pages. A keyword search of the terms (`/about/agb`) found no scraping
  clause.

### Apple Notes (checked 2026-12-24)

There is no web interface to Notes. Ways from the app into a shared note, simplest first:

| Way | Verified | Not verified |
|---|---|---|
| Copy and paste | – | – |
| Share button (`navigator.share`), then Notes, then an existing note | Apple documents saving shared files to an existing note | With text from a PWA, into a shared note |
| Shortcut called with `shortcuts://run-shortcut?name=…&input=text&text=…` | Apple documents the call. Notes on macOS 26.7 has the actions "Append to Note", "Append Markdown to Note" and "Append Checklist Item", all at the end of the note. A shortcut can be installed from an iCloud link | Call from the installed PWA, shared note, whether Markdown becomes a checklist, the way back to the app |

- From iOS 27 on "Append Text to Note" can write to a section of a note and understands Markdown (Apple's release
  notes, not tested). An own section would keep our lines apart from the household's.
- All of them only add, so entries of the household stay untouched. The app cannot read the note: it does not see what
  was ticked, and sending twice adds lines twice. Therefore 4.2 sends only new lines.
- Tried with a shortcut set up by hand and removed again (decision 140).

### REWE basket (checked 2026-12-23 and 2026-12-24, as a guest, six test lists with about 330 lines)

How it works:

- REWE's recipe pages send a form `POST https://www.rewe.de/api/recipes/mapping?servings=<n>` with the field `data` =
  the schema.org `Recipe` as JSON. It works from another site too. Undocumented, can change at any time.
- The result is `https://www.rewe.de/shop/recipes/mapping/<hash>`: a product per line, amounts and products can be
  changed, one button puts all into the basket. Delivery needs at least 50 EUR.
- Amounts stay as sent if `recipeYield` equals `servings` (tried with 2 and 1); we send 1 for both.
- A line is `<amount> <unit> <name>`: g, ml, EL, TL, Packung, Bund, Zweige, Zehen; pieces without a unit. REWE rounds up
  to packs ("300 g Prinzessbohnen": 2 x 200 g). Pieces of something sold by the bunch become bunches (2 spring onions:
  2 bunches). Lines with the same name and unit are added up, "2 Karotte" and "200 g Karotte" are not.
- Butter, salt and the like count as pantry items and are left out, also "Butter-Blätterteig".
- After a POST from another site REWE starts a new guest session: the market is forgotten and the basket is empty. After
  entering the postcode and choosing delivery the proposals show at once.
- When REWE is slow, the page shows "Konkreter Preis abhängig vom Standort" and a sum of 0.00 EUR; a reload helps.

How names matter: REWE drops words it does not know and searches for the rest, so a wrong product is worse than none.

| Sent | REWE proposed | Better | Then |
|---|---|---|---|
| Korma-Paste | vanilla paste | Kormapaste | nothing |
| Curry Paste | curry powder | Currypaste | curry paste |
| Naan-Brot | rye bread | Naan | naan |
| veganes Hack | beef | Vegan Hack | vegan mince |
| Schweinelachssteaks | cat food | Schweineschnitzel | pork schnitzel |
| Sweet Chili Soße | sweet peppers | Sweetchilisauce | chili sauce |
| Sriracha Sauce | gravy | Sriracha | sriracha mayonnaise, the sauce second |
| Kartoffeln | sweet potatoes | Speisekartoffeln | potatoes |
| Hackfleischzubereitung vom Weiderind | nothing | Rinderhackfleisch | beef mince |
| Buschbohnen | tinned wax beans | Prinzessbohnen | fresh beans |

- "laktosefrei" is dropped as well, "glutenfrei" is understood.
- Whole way from the app, week of three dishes (23 lines, postcode of Cologne's centre): a product for every line, 84.51
  EUR. Wrong: "Gewürzmischung „Hello Buon Appetito“" (seasoning for roast chicken). Inexact: grated Italian hard cheese
  (a piece of another hard cheese), sweet chili sauce (plain chili sauce), one tomato (350 g cherry tomatoes).
- Often not proposed: Cajun seasoning, korma and tikka masala paste, BBQ and hoisin sauce, salsa verde, orzo.

Terms (checked 2026-12-24; not legal advice): the terms of the customer account (read) and of the delivery service
(keyword search) say nothing about automated use, links or forms from other sites. The account must not be used by third parties (3.4) and can be
blocked for abuse or manipulation (1.11). Only usual household quantities are delivered (3.7). `robots.txt` does not list
the address. The app fits this as long as the user sends the list with a tap in the own browser, checks it and orders
alone. The terms of the pickup service and of the app were not read.

### Price sources in the household's area (checked 2026-12-24)

Goal: a shopping list with the prices at REWE (online and in store), Edeka and Aldi Süd, and what an online order at
REWE would cost. One port, one adapter per shop, own table ingredient -> shop product.

- REWE: delivery and pickup offered. Online prices per market; a plain server request gets 403. Through NordVPN, a plain
  request still gets 403 with a Cloudflare challenge (2026-12-24). Whether shelf prices
  in the store are the same is not checked.
- Aldi Süd: prices per store on aldi-sued.de (search `/suchergebnisse?q=`), store chosen in the browser; a plain
  server request gets 403, also through NordVPN (Akamai, 2026-12-24). No delivery here.
- Edeka: a local merchant delivers here and has an online shop with prices, readable with a plain request; `robots.txt`
  asks for 2 s between requests. Minimum order and fee not found. Whether shelf prices are the same is not checked.

- 2026-12-29, from a Mac at home: Aldi Süd's product API (`api.aldi-sued.de/v3/product-search`, store as
  `servicePoint`) answers 200 to curl's default name and 403 to "WhatsForDinner/1.0"; its web pages and sitemap answer
  403 to that name too. REWE's `shop/api/products` answers 200 without prices. The Edeka shop answers normally.

### Other online shops (web search 2026-12-23, not tested)

- Picnic: delivers in parts of Germany, only unofficial app API (needs the user's Picnic account).
- Knuspr: Munich, Frankfurt, Berlin; only community clients on a reverse engineered API.
- Edeka: no nationwide fresh delivery, each market decides; app "EDEKA Abhol- & Lieferservice".
- Aldi: only Aldi Süd ("meinALDI"), a test around the western Ruhr area and Lower Rhine; none from Aldi Nord.
