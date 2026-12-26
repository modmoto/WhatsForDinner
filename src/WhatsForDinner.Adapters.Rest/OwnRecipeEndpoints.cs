using WhatsForDinner.Application.Households;
using WhatsForDinner.Application.Ports;
using WhatsForDinner.Application.Recipes;
using WhatsForDinner.Contracts;
using WhatsForDinner.Domain.Common;
using WhatsForDinner.Domain.Recipes;

namespace WhatsForDinner.Adapters.Rest;

internal static class OwnRecipeEndpoints
{
    public static void MapOwnRecipes(this RouteGroupBuilder own)
    {
        own.MapGet("", async (CurrentHousehold current, OwnRecipes recipes, GetRecipeBadges badges,
            RecipeFileLinks links, IRecipePictures pictures, CancellationToken ct) =>
        {
            var all = await recipes.ListAsync(current.Id, ct);
            var mark = await badges.ExecuteAsync(current.Id, ct);
            return all.Select(r => RecipeEndpoints.ToCard(r, links, pictures, mark)).ToArray();
        });

        own.MapGet("/{id:guid}", async (Guid id, CurrentHousehold current, OwnRecipes recipes, RecipeFileLinks links,
            CancellationToken ct) => await recipes.FindAsync(current.Id, id, ct) is { } recipe
            ? Results.Ok(ToDto(recipe, links))
            : Results.NotFound());

        own.MapPost("", async (OwnRecipeDto body, CurrentHousehold current, OwnRecipes recipes, CancellationToken ct) =>
            new NewRecipeDto(await recipes.CreateAsync(current.Id, ToDraft(body), ct)));

        own.MapPut("/{id:guid}", async (Guid id, OwnRecipeDto body, CurrentHousehold current, OwnRecipes recipes,
            CancellationToken ct) => Done(await recipes.ChangeAsync(current.Id, id, ToDraft(body), ct)));

        own.MapDelete("/{id:guid}", async (Guid id, CurrentHousehold current, OwnRecipes recipes,
            CancellationToken ct) => Done(await recipes.DeleteAsync(current.Id, id, ct)));

        // the photo itself as the body; size and type are checked from its content
        own.MapPut("/{id:guid}/photo", async (Guid id, Stream body, CurrentHousehold current, OwnRecipes recipes,
            CancellationToken ct) => Done(await recipes.SavePhotoAsync(current.Id, id, body, ct)));
    }

    private static IResult Done(bool found) => found ? Results.NoContent() : Results.NotFound();

    private static OwnRecipeDraft ToDraft(OwnRecipeDto d) => new(d.Name, d.Headline, d.Servings, d.Minutes, d.Calories,
        d.Diet is null ? null : Endpoints.Parse<Diet>(d.Diet, DomainError.DietUnknown),
        [.. d.Ingredients.Select(i => new OwnIngredient(i.Name, i.Amount, i.Unit))], d.Steps,
        d.Allergens?.Select(a => Endpoints.Parse<Allergen>(a, DomainError.AllergenUnknown)).ToArray());

    private static OwnRecipeDto ToDto(Recipe recipe, RecipeFileLinks links)
    {
        var d = OwnRecipeDraft.Of(recipe.Content);
        return new OwnRecipeDto(d.Name!, d.Headline, d.Servings, d.Minutes, d.Calories, d.Diet?.ToString(),
            [.. d.Ingredients.Select(i => new OwnIngredientDto(i.Name!, i.Amount, i.Unit))], d.Steps,
            d.Allergens?.Select(a => a.ToString()).ToArray(),
            recipe.Content.Picture is { } picture ? links.UrlFor(recipe.Id, picture) : null);
    }
}
