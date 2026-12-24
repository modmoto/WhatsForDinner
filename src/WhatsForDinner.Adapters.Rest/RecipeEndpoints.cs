using WhatsForDinner.Application.Recipes;
using WhatsForDinner.Contracts;
using WhatsForDinner.Domain.Recipes;

namespace WhatsForDinner.Adapters.Rest;

internal static class RecipeEndpoints
{
    public static void MapRecipes(this RouteGroupBuilder recipes)
    {
        recipes.MapGet("/menu", async (CurrentHousehold current, GetWeekRecipes get, RecipeFileLinks links,
            CancellationToken ct) =>
        {
            var week = await get.ExecuteAsync(current.Id, ct);
            return new WeekRecipesDto(week.Week.Year, week.Week.Week, [.. week.Recipes.Select(r => ToCard(r, links))],
                week.Hidden);
        });

        recipes.MapGet("/{id:guid}", async (Guid id, int? servings, CurrentHousehold current, GetRecipe get,
            RecipeFileLinks links, CancellationToken ct) =>
            await get.ExecuteAsync(current.Id, id, servings, ct) is { } view
                ? Results.Ok(ToDto(view, links))
                : Results.NotFound());
    }

    public static RecipeCardDto ToCard(Recipe recipe, RecipeFileLinks links)
    {
        var c = recipe.Content;
        return new RecipeCardDto(recipe.Id, c.Name, c.Headline, Url(links, recipe.Id, c.Picture), Minutes(c),
            c.CaloriesPerServing);
    }

    private static RecipeDto ToDto(RecipeView view, RecipeFileLinks links)
    {
        var (id, c) = (view.Recipe.Id, view.Recipe.Content);
        return new RecipeDto(id, c.Name, c.Headline, Url(links, id, c.Picture), Url(links, id, c.Card), Minutes(c),
            c.CaloriesPerServing,
            view.Allergens is not { } a
                ? null
                : new AllergensDto([.. a.Contained.Order().Select(x => x.ToString())],
                    [.. a.TracesOnly.Order().Select(x => x.ToString())], a.HasUnspecifiedTraces, c.Allergens is not null,
                    a.IsIncomplete),
            view.Servings, view.ServingChoices,
            [
                .. view.Ingredients.Select(i => new IngredientDto(i.Name,
                    [.. i.Amounts.Select(x => x is null ? null : new AmountDto(x.Value, x.Unit.Code))])),
            ],
            [.. c.Steps.Select(s => new StepDto(s.Text, Url(links, id, s.Picture)))]);
    }

    private static string? Url(RecipeFileLinks links, Guid recipeId, string? file) =>
        file is null ? null : links.UrlFor(recipeId, file);

    private static int? Minutes(RecipeContent content) => (int?)content.CookingTime?.TotalMinutes;
}
