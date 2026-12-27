using WhatsForDinner.Application.Ports;
using WhatsForDinner.Application.Recipes;
using WhatsForDinner.Domain.Recipes;

namespace WhatsForDinner.Application.Planning;

/// <summary>Card: the source's PDF of the recipe; without one the printer lays out the rest itself.</summary>
public sealed record BookletDish(
    Guid RecipeId, string Name, string? Headline, int Servings, int? Minutes, int? Calories, byte[]? Picture,
    byte[]? Card, IReadOnlyList<int> ServingChoices, IReadOnlyList<BookletIngredient> Ingredients,
    IReadOnlyList<BookletStep> Steps, IReadOnlyList<string> Utensils, IReadOnlyList<Nutrient> Nutrition,
    IReadOnlyList<Allergen> Allergens);

/// <summary>One amount per serving choice; null: to taste.</summary>
public sealed record BookletIngredient(string Name, byte[]? Picture, IReadOnlyList<Amount?> Amounts);

public sealed record BookletStep(string? Title, string Text, byte[]? Picture);

public sealed record BookletWeek(IsoWeek Week, IReadOnlyList<BookletDish> Dishes);

public sealed record Booklet(IReadOnlyList<BookletWeek> Weeks);

public sealed record PrintedRecipe(string Name, byte[] Pdf);

/// <summary>A recipe, or the dishes of the given weeks without the skipped ones, to print.</summary>
public sealed class PrintBooklet(GetWeekPlan plans, GetRecipe recipes, IRecipeFiles files, IBookletPrinter printer)
{
    public async Task<byte[]> ExecuteAsync(Guid householdId, IReadOnlyList<IsoWeek> weeks, CancellationToken ct = default)
    {
        List<BookletWeek> booklet = [];
        foreach (var week in weeks)
        {
            List<BookletDish> dishes = [];
            var view = await plans.ExecuteAsync(householdId, week, ct);
            foreach (var dish in view?.Dishes.Where(d => !d.IsSkipped) ?? [])
                if (await recipes.ExecuteAsync(householdId, dish.Recipe.Id, dish.Servings, ct) is { } recipe)
                    dishes.Add(await DishAsync(recipe, ct));

            booklet.Add(new BookletWeek(week, dishes));
        }

        return printer.Print(new Booklet(booklet));
    }

    /// <summary>Null: there is no such recipe for this household.</summary>
    public async Task<PrintedRecipe?> RecipeAsync(Guid householdId, Guid recipeId, CancellationToken ct = default)
    {
        if (await recipes.ExecuteAsync(householdId, recipeId, ct: ct) is not { } recipe) return null;
        return new PrintedRecipe(recipe.Recipe.Content.Name, printer.PrintRecipe(await DishAsync(recipe, ct)));
    }

    private async Task<BookletDish> DishAsync(RecipeView view, CancellationToken ct)
    {
        var (id, c) = (view.Recipe.Id, view.Recipe.Content);
        var card = await ReadAsync(id, c.Card, ct);

        List<BookletIngredient> ingredients = [];
        List<BookletStep> steps = [];
        if (card is null)
        {
            foreach (var (ingredient, scaled) in c.Ingredients.Zip(view.Ingredients))
                ingredients.Add(new(ingredient.Name, await ReadAsync(id, ingredient.Picture, ct), scaled.Amounts));
            foreach (var step in c.Steps)
                steps.Add(new(step.Title, step.Text, await ReadAsync(id, step.Picture, ct)));
        }

        return new BookletDish(id, c.Name, c.Headline, view.Servings, (int?)c.CookingTime?.TotalMinutes,
            c.CaloriesPerServing, await ReadAsync(id, c.Picture, ct), card, view.ServingChoices, ingredients, steps,
            c.Utensils, c.Nutrition, [.. view.Allergens?.Contained.Order() ?? Enumerable.Empty<Allergen>()]);
    }

    private async Task<byte[]?> ReadAsync(Guid recipeId, string? name, CancellationToken ct)
    {
        if (name is null || await files.OpenReadAsync(recipeId, name, ct) is not { } file) return null;
        await using (file)
        {
            var bytes = new MemoryStream();
            await file.CopyToAsync(bytes, ct);
            return bytes.ToArray();
        }
    }
}
