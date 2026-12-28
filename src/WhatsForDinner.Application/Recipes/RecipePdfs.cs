using WhatsForDinner.Application.Ports;
using WhatsForDinner.Domain.Recipes;

namespace WhatsForDinner.Application.Recipes;

/// <summary>What the PDF of a recipe shows; the same for every household.</summary>
public sealed record RecipeSheet(
    string Name, string? Headline, int? Minutes, int? Calories, byte[]? Picture, IReadOnlyList<int> ServingChoices,
    IReadOnlyList<SheetIngredient> Ingredients, IReadOnlyList<SheetStep> Steps, IReadOnlyList<string> Utensils,
    IReadOnlyList<Nutrient> Nutrition, IReadOnlyList<Allergen> Allergens);

/// <summary>One entry per serving choice. IsUsed false: not part of it. Amount null: to taste.</summary>
public sealed record SheetIngredient(string Name, byte[]? Picture, IReadOnlyList<bool> IsUsed, IReadOnlyList<Amount?> Amounts);

public sealed record SheetStep(string? Title, string Text, byte[]? Picture);

/// <summary>The stored PDF of each recipe, made when the recipe is stored.</summary>
public sealed class RecipePdfs(IRecipeFiles files, IBookletPrinter printer, IIngredientRepository ingredients)
{
    // a new layout needs a new name, so PDFs of the old one are made again
    public const string FileName = "recipe-v6.pdf";

    private static readonly int[] Servings = [2, 3, 4];

    public async Task<byte[]> BuildAsync(Recipe recipe, CancellationToken ct = default)
    {
        var (id, c) = (recipe.Id, recipe.Content);
        var scaled = Servings.Select(c.Scaled).ToArray();
        var allergens = (await ingredients.LoadAsync(ct)).AllergensOf(c);

        List<SheetIngredient> list = [];
        for (var i = 0; i < c.Ingredients.Count; i++)
            list.Add(new(c.Ingredients[i].Name, await ReadAsync(id, c.Ingredients[i].Picture, ct),
                [.. scaled.Select(s => s[i] is not null)], [.. scaled.Select(s => s[i]?.Amount)]));

        List<SheetStep> steps = [];
        foreach (var step in c.Steps) steps.Add(new(step.Title, step.Text, await ReadAsync(id, step.Picture, ct)));

        var pdf = printer.PrintRecipe(new RecipeSheet(c.Name, c.Headline, (int?)c.CookingTime?.TotalMinutes,
            c.CaloriesPerServing, await ReadAsync(id, c.Picture, ct), Servings, list, steps, c.Utensils, c.Nutrition,
            [.. allergens?.Contained.Order() ?? Enumerable.Empty<Allergen>()]));
        await files.SaveAsync(id, FileName, new MemoryStream(pdf), ct);
        return pdf;
    }

    /// <summary>The stored one; made now if the recipe was stored before there was one.</summary>
    public async Task<byte[]> GetAsync(Recipe recipe, CancellationToken ct = default) =>
        await ReadAsync(recipe.Id, FileName, ct) ?? await BuildAsync(recipe, ct);

    public async Task<byte[]?> ReadAsync(Guid recipeId, string? name, CancellationToken ct = default)
    {
        if (name is null) return null;
        if (await files.OpenReadAsync(RecipeFolders.Of(recipeId, name), name, ct) is not { } file) return null;
        await using (file)
        {
            var bytes = new MemoryStream();
            await file.CopyToAsync(bytes, ct);
            return bytes.ToArray();
        }
    }
}
