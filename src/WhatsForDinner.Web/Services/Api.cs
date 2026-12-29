using System.Net;
using System.Net.Http.Json;
using WhatsForDinner.Contracts;

namespace WhatsForDinner.Web.Services;

/// <summary>The plan after a change, or the error code if the change was refused.</summary>
public sealed record WeekChange(WeekPlanDto? Plan, string? Error);

/// <summary>The saved value, or the error code if the server refused it.</summary>
public sealed record Saved<T>(T? Value, string? Error);

public sealed class Api(HttpClient http)
{
    public Task<OperatorDto?> OperatorAsync() => http.GetFromJsonAsync<OperatorDto>("api/operator");

    public Task<HouseholdSettingsDto> HouseholdSettingsAsync() =>
        http.GetFromJsonAsync<HouseholdSettingsDto>("api/household")!;

    public Task<Saved<HouseholdSettingsDto>> ChangeSettingsAsync(HouseholdSettingsDto settings) =>
        PutAsync<HouseholdSettingsDto, HouseholdSettingsDto>("api/household/settings", settings);

    public Task<DietProfileDto> DietProfileAsync() =>
        http.GetFromJsonAsync<DietProfileDto>("api/household/diet-profile")!;

    public Task<Saved<DietProfileDto>> ChangeDietProfileAsync(DietProfileDto profile) =>
        PutAsync<DietProfileDto, DietProfileDto>("api/household/diet-profile", profile);

    public Task<MembersDto> MembersAsync() => http.GetFromJsonAsync<MembersDto>("api/household/members")!;

    public async Task<Saved<MembersDto>> RemoveMemberAsync(string id)
    {
        using var response = await http.PostAsJsonAsync("api/household/members/remove", new RemoveMemberDto(id));
        if (response.StatusCode == HttpStatusCode.BadRequest)
            return new Saved<MembersDto>(null, (await response.Content.ReadFromJsonAsync<ErrorDto>())?.Code ?? "");
        response.EnsureSuccessStatusCode();
        return new Saved<MembersDto>(await response.Content.ReadFromJsonAsync<MembersDto>(), null);
    }

    public async Task<InvitationDto> InviteAsync()
    {
        using var response = await http.PostAsync("api/household/invitations", null);
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<InvitationDto>())!;
    }

    /// <summary>The error code if the invitation was refused, else null.</summary>
    public async Task<string?> JoinAsync(string code)
    {
        using var response = await http.PostAsJsonAsync("api/invitations/join", new JoinInvitationDto(code));
        if (response.StatusCode == HttpStatusCode.BadRequest)
            return (await response.Content.ReadFromJsonAsync<ErrorDto>())?.Code ?? "";
        response.EnsureSuccessStatusCode();
        ForgetWeeks();
        return null;
    }

    public async Task<IReadOnlyList<IngredientChoiceDto>> IngredientsAsync() =>
        await http.GetFromJsonAsync<IngredientChoiceDto[]>("api/ingredients") ?? [];

    public IReadOnlyList<IngredientChoiceDto>? LastIngredientFilters { get; private set; }

    /// <summary>Ids of ingredients and of groups to narrow recipes by.</summary>
    public async Task<IReadOnlyList<IngredientChoiceDto>> IngredientFiltersAsync() => LastIngredientFilters ??=
        await http.GetFromJsonAsync<IngredientChoiceDto[]>("api/ingredients/filters") ?? [];

    /// <summary>Null: there is no such recipe. Servings: the ones to show first, else the household's.</summary>
    public async Task<RecipeDto?> RecipeAsync(Guid id, int? servings = null)
    {
        using var response = await http.GetAsync($"api/recipes/{id}" + (servings is null ? "" : $"?servings={servings}"));
        if (response.StatusCode == HttpStatusCode.NotFound) return null;
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<RecipeDto>();
    }

    /// <summary>Shown at once when going back to the list, so the browser finds its scroll position again.</summary>
    public FavoriteRecipesDto? LastFavorites { get; private set; }

    public async Task<FavoriteRecipesDto?> FavoritesAsync() =>
        LastFavorites = await http.GetFromJsonAsync<FavoriteRecipesDto>("api/recipes/favorites");

    public IReadOnlyList<RecipeCardDto>? LastBlocked { get; private set; }

    public async Task<IReadOnlyList<RecipeCardDto>> BlockedAsync() =>
        LastBlocked = await http.GetFromJsonAsync<RecipeCardDto[]>("api/recipes/blocked") ?? [];

    public async Task<IReadOnlyList<RecipeCardDto>> OwnRecipesAsync() =>
        LastOwnRecipes = await http.GetFromJsonAsync<RecipeCardDto[]>("api/recipes/own") ?? [];

    public IReadOnlyList<RecipeCardDto>? LastOwnRecipes { get; private set; }

    /// <summary>Null: the household has no such recipe.</summary>
    public async Task<OwnRecipeDto?> OwnRecipeAsync(Guid id)
    {
        using var response = await http.GetAsync($"api/recipes/own/{id}");
        if (response.StatusCode == HttpStatusCode.NotFound) return null;
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<OwnRecipeDto>();
    }

    /// <summary>Id null: a new one. The saved value is the recipe's id.</summary>
    public async Task<Saved<Guid?>> SaveOwnRecipeAsync(Guid? id, OwnRecipeDto recipe)
    {
        using var response = id is null
            ? await http.PostAsJsonAsync("api/recipes/own", recipe)
            : await http.PutAsJsonAsync($"api/recipes/own/{id}", recipe);
        if (response.StatusCode == HttpStatusCode.BadRequest)
            return new Saved<Guid?>(null, (await response.Content.ReadFromJsonAsync<ErrorDto>())?.Code ?? "");
        response.EnsureSuccessStatusCode();
        ForgetWeeks();
        return new Saved<Guid?>(id ?? (await response.Content.ReadFromJsonAsync<NewRecipeDto>())!.Id, null);
    }

    /// <summary>The error code if the photo was refused, else null.</summary>
    public async Task<string?> UploadPhotoAsync(Guid id, byte[] photo)
    {
        using var response = await http.PutAsync($"api/recipes/own/{id}/photo", new ByteArrayContent(photo));
        if (response.StatusCode == HttpStatusCode.BadRequest)
            return (await response.Content.ReadFromJsonAsync<ErrorDto>())?.Code ?? "";
        response.EnsureSuccessStatusCode();
        ForgetWeeks();
        return null;
    }

    public async Task DeleteOwnRecipeAsync(Guid id)
    {
        (await http.DeleteAsync($"api/recipes/own/{id}")).EnsureSuccessStatusCode();
        ForgetWeeks();
    }

    /// <summary>The results loaded so far, kept like the recipe list for going back to it.</summary>
    public (string Query, FoundRecipesDto Found, int Pages)? LastSearch { get; private set; }

    public RecipeCategoriesDto? LastCategories { get; private set; }

    public async Task<RecipeCategoriesDto?> CategoriesAsync() =>
        LastCategories = await http.GetFromJsonAsync<RecipeCategoriesDto>("api/recipes/categories");

    /// <summary>The first page of the query, or the next one added to those loaded before.</summary>
    public async Task<FoundRecipesDto> SearchAsync(string query, bool more = false)
    {
        var before = more && LastSearch?.Query == query ? LastSearch : null;
        var page = (before?.Pages ?? 0) + 1;
        var found = (await http.GetFromJsonAsync<FoundRecipesDto>($"api/recipes?{query}&page={page}"))!;
        if (before is { } loaded) found = found with { Recipes = [.. loaded.Found.Recipes, .. found.Recipes] };
        LastSearch = (query, found, page);
        return found;
    }

    public Task<Saved<RecipeFeedbackDto>> RateAsync(Guid id, int? stars) =>
        PutAsync<RatingDto, RecipeFeedbackDto>($"api/recipes/{id}/rating", new RatingDto(stars));

    public Task<Saved<RecipeFeedbackDto>> MarkFavoriteAsync(Guid id, bool isFavorite) =>
        PutAsync<FavoriteDto, RecipeFeedbackDto>($"api/recipes/{id}/favorite", new FavoriteDto(isFavorite));

    public Task<Saved<RecipeFeedbackDto>> BlockAsync(Guid id, bool isBlocked) =>
        PutAsync<BlockedDto, RecipeFeedbackDto>($"api/recipes/{id}/blocked", new BlockedDto(isBlocked));

    public async Task<IngredientsAtHomeDto?> TickIngredientAsync(Guid recipeId, TickIngredientDto tick)
    {
        using var response = await http.PutAsJsonAsync($"api/recipes/{recipeId}/at-home", tick);
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<IngredientsAtHomeDto>();
    }

    public async Task<IReadOnlyList<MergeDto>> MergesAsync() =>
        (await http.GetFromJsonAsync<MergeDto[]>("api/household/merges"))!;

    public async Task<MergeWarningDto> MergeWarningAsync(string sourceId, string targetId) =>
        (await http.GetFromJsonAsync<MergeWarningDto>($"api/household/merges/{sourceId}/warning?target={targetId}"))!;

    public async Task MergeAsync(string sourceId, string targetId) =>
        (await http.PutAsJsonAsync($"api/household/merges/{sourceId}", new MergeIntoDto(targetId)))
        .EnsureSuccessStatusCode();

    public async Task SplitAsync(string sourceId) =>
        (await http.DeleteAsync($"api/household/merges/{sourceId}")).EnsureSuccessStatusCode();

    public async Task<PantryDto> PantryAsync() => (await http.GetFromJsonAsync<PantryDto>("api/pantry"))!;

    public Task<Saved<PantryDto>> CountInPantryAsync(string ingredientId, AmountDto amount) =>
        ChangedPantryAsync(http.PutAsJsonAsync($"api/pantry/{ingredientId}", amount));

    public Task<Saved<PantryDto>> ConfirmInPantryAsync(string ingredientId) =>
        ChangedPantryAsync(http.PutAsync($"api/pantry/{ingredientId}/confirmed", null));

    public Task<Saved<PantryDto>> MarkEmptyInPantryAsync(string ingredientId) =>
        ChangedPantryAsync(http.PutAsync($"api/pantry/{ingredientId}/empty", null));

    private static async Task<Saved<PantryDto>> ChangedPantryAsync(Task<HttpResponseMessage> request)
    {
        using var response = await request;
        if (response.StatusCode == HttpStatusCode.BadRequest)
            return new Saved<PantryDto>(null, (await response.Content.ReadFromJsonAsync<ErrorDto>())?.Code ?? "");
        response.EnsureSuccessStatusCode();
        return new Saved<PantryDto>(await response.Content.ReadFromJsonAsync<PantryDto>(), null);
    }

    public async Task<SpiceRackDto> SpicesAsync() => (await http.GetFromJsonAsync<SpiceRackDto>("api/pantry/spices"))!;

    public async Task<BasicsDto> BasicsAsync() => (await http.GetFromJsonAsync<BasicsDto>("api/pantry/basics"))!;

    public Task<BasicsDto> KeepBasicAsync(string ingredientId, bool isWanted) =>
        ChangedBasicsAsync(http.PutAsJsonAsync($"api/pantry/basics/{ingredientId}", new KeepBasicDto(isWanted)));

    public Task<BasicsDto> HaveBasicAsync(string ingredientId) =>
        ChangedBasicsAsync(http.PutAsync($"api/pantry/basics/{ingredientId}/at-home", null));

    private static async Task<BasicsDto> ChangedBasicsAsync(Task<HttpResponseMessage> request)
    {
        using var response = await request;
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<BasicsDto>())!;
    }

    public async Task<Saved<ShoppingListDto>> AddBasicAsync(WeekDto week, string ingredientId)
    {
        using var response = await http.PutAsync($"{Url(week)}/shopping-list/basics/{ingredientId}", null);
        if (response.StatusCode == HttpStatusCode.BadRequest)
            return new Saved<ShoppingListDto>(null, (await response.Content.ReadFromJsonAsync<ErrorDto>())?.Code ?? "");
        response.EnsureSuccessStatusCode();
        return new Saved<ShoppingListDto>(await response.Content.ReadFromJsonAsync<ShoppingListDto>(), null);
    }

    public async Task<AccessDto> AccessAsync() => (await http.GetFromJsonAsync<AccessDto>("api/access"))!;

    public Task<PushKeyDto> PushKeyAsync() => http.GetFromJsonAsync<PushKeyDto>("api/push")!;

    public async Task SubscribeAsync(PushSubscriptionDto subscription) =>
        (await http.PutAsJsonAsync("api/push/subscription", subscription)).EnsureSuccessStatusCode();

    public async Task UnsubscribeAsync(string endpoint) =>
        (await http.PostAsJsonAsync("api/push/subscription/remove", new PushEndpointDto(endpoint)))
        .EnsureSuccessStatusCode();

    /// <summary>The household looked at this week, so it is not reminded of it. Never fails: it only costs a reminder.</summary>
    public async Task SeenAsync(WeekDto week)
    {
        try { using var response = await http.PutAsync($"{Url(week)}/seen", null); }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException) { }
    }

    private readonly Dictionary<WeekDto, WeekPlanDto> _plans = [];

    /// <summary>Kept like the recipe list, to show the week at once when going back to it.</summary>
    public IReadOnlyList<WeekDto>? LastWeeks { get; private set; }

    public WeekPlanDto? LastPlan(WeekDto week) => _plans.GetValueOrDefault(week);

    public async Task<IReadOnlyList<WeekDto>> WeeksAsync() =>
        LastWeeks = await http.GetFromJsonAsync<WeekDto[]>("api/weeks") ?? [];

    public async Task<IReadOnlyList<BookletDto>> BookletsAsync() =>
        await http.GetFromJsonAsync<BookletDto[]>("api/weeks/booklets") ?? [];

    public async Task<WeekPlanDto> WeekPlanAsync(WeekDto week) =>
        Keep((await http.GetFromJsonAsync<WeekPlanDto>(Url(week)))!);

    /// <summary>InsteadOf: the dish to give up if the week is full.</summary>
    public Task<WeekChange> PlanDishAsync(WeekDto week, Guid recipeId, Guid? insteadOf = null) =>
        ChangeAsync($"{Url(week)}/dishes/{recipeId}", new PlanDishDto(insteadOf));

    public Task<WeekChange> SkipDishAsync(WeekDto week, Guid recipeId, bool isSkipped) =>
        ChangeAsync($"{Url(week)}/dishes/{recipeId}/skipped", new SkippedDto(isSkipped));

    public Task<WeekChange> ChangeMixAsync(WeekDto week, IReadOnlyList<string>? mix) =>
        ChangeAsync($"{Url(week)}/mix", new WeekMixDto(mix));

    private static string Url(WeekDto week) => $"api/weeks/{week.Year}/{week.Week}";

    private async Task<WeekChange> ChangeAsync<T>(string url, T body)
    {
        using var response = await http.PutAsJsonAsync(url, body);
        if (response.StatusCode == HttpStatusCode.BadRequest)
            return new WeekChange(null, (await response.Content.ReadFromJsonAsync<ErrorDto>())?.Code ?? "");
        response.EnsureSuccessStatusCode();
        return new WeekChange(Keep((await response.Content.ReadFromJsonAsync<WeekPlanDto>())!), null);
    }

    private async Task<Saved<TResult>> PutAsync<TBody, TResult>(string url, TBody body)
    {
        using var response = await http.PutAsJsonAsync(url, body);
        if (response.StatusCode == HttpStatusCode.BadRequest)
            return new Saved<TResult>(default, (await response.Content.ReadFromJsonAsync<ErrorDto>())?.Code ?? "");
        response.EnsureSuccessStatusCode();
        ForgetWeeks();
        return new Saved<TResult>((await response.Content.ReadFromJsonAsync<TResult>())!, null);
    }

    /// <summary>A changed profile, setting or rating can change dishes; the lists are fetched again instead of shown stale.</summary>
    private void ForgetWeeks()
    {
        LastFavorites = null;
        LastBlocked = null;
        LastSearch = null;
        LastCategories = null;
        LastOwnRecipes = null;
        LastWeeks = null;
        _plans.Clear();
    }

    private WeekPlanDto Keep(WeekPlanDto plan) => _plans[new WeekDto(plan.Year, plan.Week)] = plan;

    /// <summary>Null: a week that is over and was never planned.</summary>
    public async Task<ShoppingListDto?> ShoppingListAsync(WeekDto week)
    {
        using var response = await http.GetAsync($"{Url(week)}/shopping-list");
        if (response.StatusCode == HttpStatusCode.NotFound) return null;
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<ShoppingListDto>();
    }

    /// <summary>Tick null: open again.</summary>
    public async Task<Saved<ShoppingListDto>> TickAsync(WeekDto week, string key, string? tick)
    {
        using var response = await http.PutAsJsonAsync($"{Url(week)}/shopping-list/ticks", new ShoppingTickDto(key, tick));
        if (response.StatusCode == HttpStatusCode.BadRequest)
            return new Saved<ShoppingListDto>(null, (await response.Content.ReadFromJsonAsync<ErrorDto>())?.Code ?? "");
        response.EnsureSuccessStatusCode();
        return new Saved<ShoppingListDto>(await response.Content.ReadFromJsonAsync<ShoppingListDto>(), null);
    }

    /// <summary>Null: a week that is over and was never planned.</summary>
    public async Task<PriceComparisonDto?> PricesAsync(WeekDto week)
    {
        using var response = await http.GetAsync($"{Url(week)}/shopping-list/prices");
        if (response.StatusCode == HttpStatusCode.NotFound) return null;
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<PriceComparisonDto>();
    }

    public async Task<PriceComparisonDto> ComparePricesAsync(WeekDto week)
    {
        using var response = await http.PostAsync($"{Url(week)}/shopping-list/prices", null);
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<PriceComparisonDto>())!;
    }

    public async Task BasketSentAsync(WeekDto week) =>
        (await http.PostAsync($"{Url(week)}/shopping-list/basket-sent", null)).EnsureSuccessStatusCode();

    public Task<SyncStatusDto?> SyncStatusAsync() => http.GetFromJsonAsync<SyncStatusDto>("api/admin/sync");

    public async Task RequestSyncAsync() => (await http.PostAsync("api/admin/sync", null)).EnsureSuccessStatusCode();

    public Task<ArchiveStatusDto?> ArchiveStatusAsync() => http.GetFromJsonAsync<ArchiveStatusDto>("api/admin/archive");

    public Task<ArchiveStatusDto> StartArchiveSyncAsync() => ArchiveActionAsync("start");

    public Task<ArchiveStatusDto> StopArchiveSyncAsync() => ArchiveActionAsync("stop");

    private async Task<ArchiveStatusDto> ArchiveActionAsync(string action)
    {
        using var response = await http.PostAsync($"api/admin/archive/{action}", null);
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<ArchiveStatusDto>())!;
    }

    public Task<UnknownIngredientsDto?> UnknownIngredientsAsync() =>
        http.GetFromJsonAsync<UnknownIngredientsDto>("api/admin/unknown-ingredients");

    public async Task OpenDashboardSessionAsync() =>
        (await http.PostAsync("api/admin/dashboard-session", null)).EnsureSuccessStatusCode();

    public async Task CloseDashboardSessionAsync() =>
        (await http.DeleteAsync("api/dashboard-session")).EnsureSuccessStatusCode();
}
