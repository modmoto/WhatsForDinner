namespace WhatsForDinner.Contracts;

public sealed record ErrorDto(string Code);

public sealed record AuthConfigDto(string Authority, string ClientId, IReadOnlyList<string> Scopes);

/// <summary>Who runs the app; Phone may be empty.</summary>
public sealed record OperatorDto(string Name, string Street, string City, string Phone, string Email);

/// <summary>
/// ProposalCount null: as many as the menu of the week has. Mix: wishes of every week without its own, each Meat,
/// Fish or Vegetarian.
/// </summary>
public sealed record HouseholdSettingsDto(
    int DishesPerWeek, int DefaultServings, int? ProposalCount, IReadOnlyList<string> Mix);

/// <summary>
/// Diet: Vegetarian, Vegan or null for everything. AvoidTraces: allergies also rule out "may contain traces".
/// NeverEat: ids of ingredients.
/// </summary>
public sealed record DietProfileDto(
    string? Diet, IReadOnlyList<string> Allergies, bool AvoidTraces, IReadOnlyList<string> NeverEat);

/// <summary>Name null: not known.</summary>
public sealed record MemberDto(string Id, string? Name, bool IsYou);

public sealed record MembersDto(IReadOnlyList<MemberDto> Members);

public sealed record RemoveMemberDto(string Id);

/// <summary>Code: of the invitation link; it can be used once.</summary>
public sealed record InvitationDto(string Code, DateTimeOffset ExpiresAt);

public sealed record JoinInvitationDto(string Code);

/// <summary>
/// An ingredient to choose; Aliases are other names to find it by. Pack: content of a usual pack, null if not known.
/// IsBought false: it does not belong in a pantry, such as water.
/// </summary>
public sealed record IngredientChoiceDto(
    string Id, string Name, IReadOnlyList<string> Aliases, AmountDto? Pack = null, bool IsBought = true,
    string? PictureUrl = null, string? Aisle = null, bool CanBeBasic = false);

/// <summary>State: Missing, Low or AtHome. IsWanted false: the household does not keep it at home.</summary>
public sealed record BasicDto(string Id, string Name, string Aisle, AmountDto Pack, string State, bool IsWanted,
    string? PictureUrl = null);

/// <summary>
/// In the order one walks through the shop. Text and Basket: a pack of each wanted basic that is not at home, empty
/// and null if nothing is missing.
/// </summary>
public sealed record BasicsDto(IReadOnlyList<BasicDto> Items, string Text, BasketFormDto? Basket = null);

public sealed record KeepBasicDto(bool IsWanted);

public sealed record PantryDto(IReadOnlyList<PantryItemDto> Items, IReadOnlyList<string>? Merged = null);

/// <summary>The household treats the source as the target.</summary>
public sealed record MergeDto(string SourceId, string SourceName, string TargetId, string TargetName);

/// <summary>What buying the target instead adds. LostDiet: "Vegan", "Vegetarian" or null.</summary>
public sealed record MergeWarningDto(IReadOnlyList<string> Allergens, string? LostDiet);

public sealed record MergeIntoDto(string TargetId);

/// <summary>
/// Rest: null if nothing is left. IsEstimate: calculated from the dishes since the household counted it. State: Enough,
/// Low (ask whether there is enough) or Empty. Planned: what the dishes of the open weeks need, null for none.
/// </summary>
public sealed record PantryItemDto(
    string IngredientId, string Name, AmountDto? Rest, bool IsEstimate, string State, AmountDto? Planned,
    string Aisle = "", string? PictureUrl = null);

/// <summary>
/// Name: as the recipe has it. Servings: how many the dish is cooked for. Choices: to answer for. PartId: only this
/// part of a spice mix.
/// </summary>
public sealed record TickIngredientDto(
    string Name, int Servings, bool IsAtHome, IReadOnlyList<int> Choices, string? PartId = null);

/// <summary>In the order of the recipe's ingredients and of the choices, see <see cref="IngredientDto"/>.</summary>
public sealed record IngredientsAtHomeDto(IReadOnlyList<IReadOnlyList<bool?>> IsAtHome);

/// <summary>Latest null: never run.</summary>
public sealed record SyncStatusDto(SyncRunDto? Latest);

/// <summary>State: Running, Done, Refused or Failed.</summary>
public sealed record SyncRunDto(
    DateTimeOffset StartedAt, DateTimeOffset? FinishedAt, string State, int Weeks, int Dishes, int PagesRead,
    int NewRecipes, int ChangedRecipes, int Failures, IReadOnlyList<string> Failed);

/// <summary>
/// The sync of all recipes. State: NeverStarted, Running, Stopped, Done, Refused, Failed or DiskFull. Total: listed
/// recipes, Done of them read, Gone without a recipe at their address.
/// </summary>
public sealed record ArchiveStatusDto(
    string State, bool CanStart, bool CanStop, DateTimeOffset? StartedAt, DateTimeOffset? UpdatedAt, int Total, int Done,
    int Failed, int Gone, long FreeBytes, long KeepFreeBytes);

/// <summary>Names: how many different ones the recipes use, the unknown ones included.</summary>
public sealed record UnknownIngredientsDto(int Names, IReadOnlyList<UnknownIngredientDto> Unknown);

/// <summary>MissingParts: what the catalogue lacks, only a part of the name for "A/B".</summary>
public sealed record UnknownIngredientDto(string Name, IReadOnlyList<string> MissingParts, int Recipes);

/// <summary>
/// One page of the results. Total: of all pages. Hidden: how many more the diet profile does not allow.
/// </summary>
public sealed record FoundRecipesDto(IReadOnlyList<RecipeCardDto> Recipes, int Total, int Hidden, bool HasMore);

public sealed record CategoryDto(string Name, int Recipes);

public sealed record RecipeCategoriesDto(IReadOnlyList<CategoryDto> Categories, IReadOnlyList<CategoryDto> Cuisines);

/// <summary>
/// Picture URLs are signed and expire after a while, as all file URLs of a recipe. Rating: the household's
/// stars or null. Badge: New or null, always null with a rating. IngredientsAtHome: of how many of the
/// IngredientsCounted there is enough in the pantry. FilterKeys: what the ingredient filter looks for. Preview: a tiny
/// data URL of the picture.
/// </summary>
public sealed record RecipeCardDto(
    Guid Id, string Name, string? Headline, string? PictureUrl, int? Minutes, int? Calories, string? Badge = null,
    int? Rating = null, int IngredientsAtHome = 0, int IngredientsCounted = 0, IReadOnlyList<string>? FilterKeys = null,
    string? Preview = null);

/// <summary>Amount null: to taste. Unit: g, kg, ml, l, tbsp, tsp, piece, pack or sprig.</summary>
public sealed record OwnIngredientDto(string Name, decimal? Amount, string? Unit);

/// <summary>
/// A recipe the household writes itself, amounts for Servings. Allergens null: not said, which is not the same as
/// none. PictureUrl is only read; the photo is uploaded on its own.
/// </summary>
public sealed record OwnRecipeDto(
    string Name, string? Headline, int Servings, int? Minutes, int? Calories, string? Diet,
    IReadOnlyList<OwnIngredientDto> Ingredients, IReadOnlyList<string> Steps, IReadOnlyList<string>? Allergens,
    string? PictureUrl = null);

public sealed record NewRecipeDto(Guid Id);

/// <summary>Calories are per serving. Allergens null: neither the source nor the ingredients say anything.</summary>
public sealed record RecipeDto(
    Guid Id, string Name, string? Headline, string? PictureUrl, string PdfUrl, int? Minutes, int? Calories,
    AllergensDto? Allergens, int Servings, IReadOnlyList<int> ServingChoices,
    IReadOnlyList<IngredientDto> Ingredients, IReadOnlyList<StepDto> Steps, RecipeFeedbackDto Feedback,
    bool IsOwn = false);

/// <summary>A dish of a week that is over: cooked unless skipped.</summary>
public sealed record PastDishDto(int Year, int Week, bool IsSkipped);

/// <summary>Rating: 1 to MaxRating, null for none. Past: the latest weeks first.</summary>
public sealed record RecipeFeedbackDto(
    int? Rating, int MaxRating, bool IsFavorite, int TimesCooked, IReadOnlyList<PastDishDto> Past,
    bool IsBlocked = false);

/// <summary>Stars null: no rating.</summary>
public sealed record RatingDto(int? Stars);

public sealed record FavoriteDto(bool IsFavorite);

public sealed record BlockedDto(bool IsBlocked);

/// <summary>Hidden: how many more favorites the diet profile does not allow.</summary>
public sealed record FavoriteRecipesDto(IReadOnlyList<RecipeCardDto> Recipes, int Hidden);

/// <summary>
/// Contained also holds the allergens known of the ingredients. FromSource false: the source gives no data.
/// Incomplete: the source declares more than we understand.
/// </summary>
public sealed record AllergensDto(
    IReadOnlyList<string> Contained, IReadOnlyList<string> Traces, bool HasUnspecifiedTraces, bool FromSource,
    bool Incomplete);

/// <summary>
/// One amount per serving choice; null: to taste. IsAtHome per serving choice: there is enough in the pantry; null: it cannot be ticked off.
/// </summary>
public sealed record IngredientDto(
    string Name, IReadOnlyList<AmountDto?> Amounts, IReadOnlyList<bool?> IsAtHome,
    IReadOnlyList<MixPartDto>? Mix = null, string? PictureUrl = null,
    IReadOnlyList<bool>? IsUsed = null);

/// <summary>A part of a spice mix, IsAtHome per serving choice. Id null: unknown, so it cannot be ticked off.</summary>
public sealed record MixPartDto(
    string? Id, string Name, IReadOnlyList<bool?> IsAtHome, string? PictureUrl = null);

public sealed record AmountDto(decimal Value, string Unit);

public sealed record StepDto(string Text, string? PictureUrl);

public sealed record WeekDto(int Year, int Week);

/// <summary>Null: the server sends no reminders.</summary>
public sealed record PushKeyDto(string? PublicKey);

public sealed record PushSubscriptionDto(string Endpoint, string P256dh, string Auth);

public sealed record PushEndpointDto(string Endpoint);

/// <summary>A signed link to the PDF of the recipes of these ISO weeks.</summary>
public sealed record BookletDto(IReadOnlyList<int> Weeks, string Url);

/// <summary>
/// Proposals: what to choose from, planned dishes included, empty for a week that is over. HasOwnMix false: Mix is the general
/// one of the household. UnfilledWishes: wishes of the mix no dish could be found for. MissingDishes: how many fewer
/// than the dishes per week could be planned. Hidden: dishes of the menu the diet profile does not allow.
/// </summary>
public sealed record WeekPlanDto(
    int Year, int Week, bool IsOver, bool HasMenu, IReadOnlyList<PlannedDishDto> Dishes,
    IReadOnlyList<ProposalDto> Proposals, IReadOnlyList<string> Mix, bool HasOwnMix,
    IReadOnlyList<string> UnfilledWishes, int MissingDishes, int Hidden);

/// <summary>Wishes: which wishes of a mix the recipe fulfils.</summary>
public sealed record ProposalDto(RecipeCardDto Recipe, IReadOnlyList<string> Wishes);

/// <summary>IsChosen false: only picked by the app. IsSkipped: removed, its place is free for another dish.</summary>
public sealed record PlannedDishDto(RecipeCardDto Recipe, int Servings, bool IsSkipped, bool IsChosen);

/// <summary>InsteadOf: the dish to give up; needed if the answer without it is the error WeekFull.</summary>
public sealed record PlanDishDto(Guid? InsteadOf);

public sealed record SkippedDto(bool IsSkipped);

/// <summary>Mix null: the general one of the household again.</summary>
public sealed record WeekMixDto(IReadOnlyList<string>? Mix);

/// <summary>
/// Items (also empty staples) and Staples (probably at home) are in the order one walks through the shop. Text: German, for copying, one
/// line per item that is still open, the staples at the end under a heading; empty if nothing is open.
/// </summary>
public sealed record ShoppingListDto(
    int Year, int Week, bool IsOver, IReadOnlyList<ShoppingItemDto> Items, IReadOnlyList<ShoppingItemDto> Staples,
    string Text, BasketFormDto? Basket = null, IReadOnlyList<BasicDto>? Refill = null);

/// <summary>
/// Aisle: a value of the domain's Aisle; null: unknown ingredient, named as in the recipe. Amounts: stand side by side
/// if their units do not convert, none if only used to taste. IsUsedToTaste: at least one dish gives no amount. Tick:
/// Bought, HaveIt or null for open; it opens again by itself when the week needs more than at the time of ticking.
/// IsStockUp: for the pantry, Amounts are packs to buy. IsLow: there may not be enough of the staple.
/// </summary>
public sealed record ShoppingItemDto(
    string Key, string Name, string? Aisle, IReadOnlyList<AmountDto> Amounts, bool IsUsedToTaste, string? Tick,
    bool IsStockUp = false, bool IsLow = false, string? PictureUrl = null);

/// <summary>
/// To be posted by the browser itself with one field, to fill the basket at REWE. Null in the list: nothing to order.
/// </summary>
public sealed record BasketFormDto(string Action, string Field, string Value);

/// <summary>Key: of the item. Tick: Bought, HaveIt or null for open again.</summary>
public sealed record ShoppingTickDto(string Key, string? Tick);

/// <summary>Id null: unknown, so it cannot be ticked off.</summary>
public sealed record SpicePartDto(string? Id, string Name, bool IsAtHome, string? PictureUrl = null);

/// <summary>IsSubstitute: the parts are what is bought instead, not what it is mixed from.</summary>
public sealed record SpiceMixDto(
    string Id, string Name, int Uses, bool IsSubstitute, IReadOnlyList<SpicePartDto> Parts, string? PictureUrl = null);

/// <summary>State as in the pantry, null: never said.</summary>
public sealed record SpiceDto(
    string Id, string Name, int Uses, string? State, AmountDto? Rest, AmountDto? Pack,
    string? PictureUrl = null);

public sealed record SpiceRackDto(IReadOnlyList<SpiceMixDto> Mixes, IReadOnlyList<SpiceDto> Spices);

/// <summary>Until: the end of the trial, null for a user with the role.</summary>
public sealed record AccessDto(bool MayUse, DateTimeOffset? Until);

/// <summary>Shop: Rewe, Aldi or Edeka. Cost: of Packs packs of the product.</summary>
public sealed record QuoteDto(string Shop, string Product, decimal Price, int Packs, decimal Cost);

/// <summary>Key: of the item of the shopping list. Quotes: the cheapest first.</summary>
public sealed record ItemPriceDto(string Key, string Name, IReadOnlyList<QuoteDto> Quotes);

/// <summary>Everything in one shop. Missing: items it has no price for, so they are not in Sum.</summary>
public sealed record ShopTotalDto(string Shop, decimal Sum, int Priced, IReadOnlyList<string> Missing);

/// <summary>RequestedAt null: never asked for this week. FailedShops: did not answer at the last run.</summary>
public sealed record PriceComparisonDto(
    DateTimeOffset? RequestedAt, bool IsRunning, IReadOnlyList<string> FailedShops, IReadOnlyList<ItemPriceDto> Items,
    IReadOnlyList<ShopTotalDto> Shops, decimal CheapestMix);
