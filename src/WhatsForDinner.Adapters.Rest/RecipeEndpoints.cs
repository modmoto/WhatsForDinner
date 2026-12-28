using WhatsForDinner.Application.Households;
using WhatsForDinner.Application.Pantry;
using WhatsForDinner.Application.Ports;
using WhatsForDinner.Application.Recipes;
using WhatsForDinner.Contracts;
using WhatsForDinner.Domain.Households;
using WhatsForDinner.Domain.Recipes;

namespace WhatsForDinner.Adapters.Rest;

internal static class RecipeEndpoints
{
    public static void MapRecipes(this RouteGroupBuilder recipes)
    {
        recipes.MapGet("/favorites", async (CurrentHousehold current, GetFavoriteRecipes get, GetRecipeBadges badges,
            RecipeFileLinks links, IRecipePictures pictures, CancellationToken ct) =>
        {
            var favorites = await get.ExecuteAsync(current.Id, ct);
            var mark = await badges.ExecuteAsync(current.Id, ct);
            return new FavoriteRecipesDto([.. favorites.Recipes.Select(r => ToCard(r, links, pictures, mark))], favorites.Hidden);
        });

        recipes.MapGet("/blocked", async (CurrentHousehold current, GetBlockedRecipes get, GetRecipeBadges badges,
            RecipeFileLinks links, IRecipePictures pictures, CancellationToken ct) =>
        {
            var blocked = await get.ExecuteAsync(current.Id, ct);
            var mark = await badges.ExecuteAsync(current.Id, ct);
            return blocked.Select(r => ToCard(r, links, pictures, mark)).ToArray();
        });

        recipes.MapGet("", async (string? category, string? cuisine, string? q, int? page, string? sort,
            string? ingredients, CurrentHousehold current,
            SearchRecipes search, GetRecipeBadges badges, RecipeFileLinks links,
            IRecipePictures pictures, CancellationToken ct) =>
        {
            var found = await search.ExecuteAsync(current.Id, new RecipeSearch(category, cuisine, q, ingredients), page ?? 1, RecipeOrders.Parse(sort),
                ct);
            var mark = await badges.ExecuteAsync(current.Id, ct);
            return new FoundRecipesDto([.. found.Recipes.Select(r => ToCard(r, links, pictures, mark))], found.Total,
                found.Hidden, found.HasMore);
        });

        recipes.MapGet("/categories", async (CurrentHousehold current, SearchRecipes search, CancellationToken ct) =>
        {
            var all = await search.CategoriesAsync(current.Id, ct);
            return new RecipeCategoriesDto(
                [.. all.Categories.Select(c => new CategoryDto(c.Name, c.Recipes))],
                [.. all.Cuisines.Select(c => new CategoryDto(c.Name, c.Recipes))]);
        });

        recipes.MapGroup("/own").MapOwnRecipes();

        recipes.MapGet("/{id:guid}", async (Guid id, int? servings, CurrentHousehold current, GetRecipe get,
            GetIngredientPictures pictures,
            GetRecipeRecords records, RecipeFileLinks links, CancellationToken ct) =>
        {
            if (await get.ExecuteAsync(current.Id, id, servings, ct) is not { } view) return Results.NotFound();
            var record = (await records.ExecuteAsync(current.Id, ct)).GetValueOrDefault(id)
                         ?? new RecipeRecord(current.Id, id);
            return Results.Ok(ToDto(view, record, links, current.Id, await pictures.ExecuteAsync(ct)));
        });

        recipes.MapPut("/{id:guid}/rating", async (Guid id, RatingDto body, CurrentHousehold current,
                GiveFeedback feedback, CancellationToken ct) =>
            Result(await feedback.RateAsync(current.Id, id, body.Stars, ct)));

        recipes.MapPut("/{id:guid}/favorite", async (Guid id, FavoriteDto body, CurrentHousehold current,
                GiveFeedback feedback, CancellationToken ct) =>
            Result(await feedback.MarkFavoriteAsync(current.Id, id, body.IsFavorite, ct)));

        recipes.MapPut("/{id:guid}/blocked", async (Guid id, BlockedDto body, CurrentHousehold current,
                GiveFeedback feedback, CancellationToken ct) =>
            Result(await feedback.BlockAsync(current.Id, id, body.IsBlocked, ct)));

        // the name in the body: it can hold slashes
        recipes.MapPut("/{id:guid}/at-home", async (Guid id, TickIngredientDto body, CurrentHousehold current,
                TickRecipeIngredient tick, CancellationToken ct) =>
            await tick.ExecuteAsync(current.Id, id, body.Name, body.Servings, body.IsAtHome, body.Choices, body.PartId, ct) is { } atHome
                ? Results.Ok(new IngredientsAtHomeDto(atHome))
                : Results.NotFound());
    }

    public static RecipeCardDto ToCard(
        Recipe recipe, RecipeFileLinks links, IRecipePictures pictures, Func<Recipe, CardMark> mark)
    {
        var (c, m) = (recipe.Content, mark(recipe));
        return new RecipeCardDto(recipe.Id, c.Name, c.Headline, Url(links, recipe.Id, c.Picture), Minutes(c),
            c.CaloriesPerServing, m.Badge?.ToString(), m.Rating,
            m.AtHome.AtHome, m.AtHome.Total, m.FilterKeys,
            c.Picture is { } picture && pictures.Preview(recipe.Id, picture) is { } preview
                ? $"data:image/webp;base64,{Convert.ToBase64String(preview)}"
                : null);
    }

    private static IResult Result(RecipeRecord? record) =>
        record is null ? Results.NotFound() : Results.Ok(ToDto(record));

    // enough to correct the last weeks
    private static RecipeFeedbackDto ToDto(RecipeRecord r) => new(r.Rating, RecipeRecord.MaxRating, r.IsFavorite,
        r.TimesCooked, [.. r.Past.Take(3).Select(p => new PastDishDto(p.Week.Year, p.Week.Week, p.IsSkipped))], r.IsBlocked);

    private static RecipeDto ToDto(RecipeView view, RecipeRecord record, RecipeFileLinks links,
        Guid householdId, IngredientPictureFiles pictures)
    {
        var byName = IngredientPictureLinks.Linked(pictures.ByName, links);
        var byId = IngredientPictureLinks.Linked(pictures.ById, links);
        var (id, c) = (view.Recipe.Id, view.Recipe.Content);
        return new RecipeDto(id, c.Name, c.Headline, Url(links, id, c.Picture), links.PdfUrlFor(householdId, id), Minutes(c),
            c.CaloriesPerServing,
            view.Allergens is not { } a
                ? null
                : new AllergensDto([.. a.Contained.Order().Select(x => x.ToString())],
                    [.. a.TracesOnly.Order().Select(x => x.ToString())], a.HasUnspecifiedTraces, c.Allergens is not null,
                    a.IsIncomplete),
            view.Servings, view.ServingChoices,
            [
                .. view.Ingredients.Select((i, n) => new IngredientDto(i.Name,
                    ToDto(i.Amounts), i.IsAtHome,
                    [.. i.Mix.Select(p => new MixPartDto(p.Id, p.Name, p.IsAtHome, byId(p.Id)))],
                    // the recipe's own picture, else one of another recipe for the same name
                    c.Ingredients[n].Picture is { } file
                        ? links.UrlFor(RecipeFolders.Ingredients, file)
                        : byName(i.Name),
                    i.IsUsed)),
            ],
            [.. c.Steps.Select(s => new StepDto(s.Text, Url(links, id, s.Picture)))], ToDto(record),
            view.Recipe.Source is HouseholdSource);
    }

    private static AmountDto?[] ToDto(IReadOnlyList<Amount?> amounts) =>
        [.. amounts.Select(x => x is null ? null : new AmountDto(x.Value, x.Unit.Code))];

    private static string? Url(RecipeFileLinks links, Guid recipeId, string? file) =>
        file is null ? null : links.UrlFor(recipeId, file);

    private static int? Minutes(RecipeContent content) => (int?)content.CookingTime?.TotalMinutes;
}
