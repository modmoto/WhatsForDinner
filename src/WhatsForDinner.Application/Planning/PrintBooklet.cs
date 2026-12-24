using WhatsForDinner.Application.Ports;
using WhatsForDinner.Domain.Recipes;

namespace WhatsForDinner.Application.Planning;

/// <summary>Card: the source's PDF of the recipe; without one the printer lays out the rest itself.</summary>
public sealed record BookletDish(
    Guid RecipeId, string Name, string? Headline, int Servings, int? Minutes, int? Calories, byte[]? Picture,
    byte[]? Card, IReadOnlyList<ScaledIngredient> Ingredients, IReadOnlyList<string> Steps);

public sealed record BookletWeek(IsoWeek Week, IReadOnlyList<BookletDish> Dishes);

public sealed record Booklet(IReadOnlyList<BookletWeek> Weeks);

/// <summary>The dishes of the given weeks to print, without the skipped ones.</summary>
public sealed class PrintBooklet(GetWeekPlan plans, IRecipeFiles files, IBookletPrinter printer)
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
                    c.CaloriesPerServing, await ReadAsync(id, c.Picture, ct), await ReadAsync(id, c.Card, ct),
                    dish.Recipe.IngredientsFor(dish.Servings), [.. c.Steps.Select(s => s.Text)]));
            }

            booklet.Add(new BookletWeek(week, dishes));
        }

        return printer.Print(new Booklet(booklet));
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
