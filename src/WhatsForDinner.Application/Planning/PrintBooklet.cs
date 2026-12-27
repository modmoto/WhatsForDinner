using WhatsForDinner.Application.Ports;
using WhatsForDinner.Application.Recipes;
using WhatsForDinner.Domain.Recipes;

namespace WhatsForDinner.Application.Planning;

public sealed record BookletDish(
    Guid RecipeId, string Name, string? Headline, int Servings, int? Minutes, int? Calories, byte[]? Picture,
    byte[] Pdf);

public sealed record BookletWeek(IsoWeek Week, IReadOnlyList<BookletDish> Dishes);

public sealed record Booklet(IReadOnlyList<BookletWeek> Weeks);

public sealed record PrintedRecipe(string Name, byte[] Pdf);

/// <summary>A recipe, or the dishes of the given weeks without the skipped ones, to print.</summary>
public sealed class PrintBooklet(
    GetWeekPlan plans, IRecipeRepository recipes, RecipePdfs pdfs, IBookletPrinter printer)
{
    public async Task<byte[]> ExecuteAsync(Guid householdId, IReadOnlyList<IsoWeek> weeks, CancellationToken ct = default)
    {
        List<BookletWeek> booklet = [];
        foreach (var week in weeks)
        {
            List<BookletDish> dishes = [];
            var view = await plans.ExecuteAsync(householdId, week, ct);
            foreach (var dish in view?.Dishes.Where(d => !d.IsSkipped) ?? [])
            {
                var (id, c) = (dish.Recipe.Id, dish.Recipe.Content);
                dishes.Add(new BookletDish(id, c.Name, c.Headline, dish.Servings, (int?)c.CookingTime?.TotalMinutes,
                    c.CaloriesPerServing, await pdfs.ReadAsync(id, c.Picture, ct),
                    await pdfs.GetAsync(dish.Recipe, ct)));
            }

            booklet.Add(new BookletWeek(week, dishes));
        }

        return printer.Print(new Booklet(booklet));
    }

    /// <summary>Null: there is no such recipe for this household.</summary>
    public async Task<PrintedRecipe?> RecipeAsync(Guid householdId, Guid recipeId, CancellationToken ct = default) =>
        (await recipes.FindAsync(recipeId, ct))?.Recipe is { } recipe && recipe.IsVisibleTo(householdId)
            ? new PrintedRecipe(recipe.Content.Name, await pdfs.GetAsync(recipe, ct))
            : null;
}
