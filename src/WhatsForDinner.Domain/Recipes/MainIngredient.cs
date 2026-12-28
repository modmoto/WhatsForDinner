namespace WhatsForDinner.Domain.Recipes;

/// <summary>
/// What a dish is about: its heaviest meat or fish, otherwise its heaviest ingredient. Key is the id of the
/// ingredient, or the recipe's name for it if the catalogue lacks it; then the kind is null.
/// </summary>
public sealed record MainIngredient(string Key, IngredientKind? Kind)
{
    private const int Servings = 2;

    /// <summary>Less meat or fish is seasoning, such as broth or anchovies.</summary>
    private const decimal LeastGrams = 50;

    /// <summary>A guess for whole cuts, such as a duck breast.</summary>
    private const decimal GramsPerPiece = 125;

    /// <summary>Null: no amount can be compared.</summary>
    public static MainIngredient? Of(RecipeContent recipe, IngredientCatalogue catalogue)
    {
        List<(MainIngredient Main, decimal Grams)> weighed = [];
        foreach (var ingredient in recipe.Scaled(Servings).OfType<ScaledIngredient>())
        {
            var amount = ingredient.Amount;
            var grams = amount?.Unit == Unit.Gram ? amount.Value : 0;
            var match = catalogue.Match(ingredient.Name);
            if (!match.IsComplete) weighed.Add((new(ingredient.Name, null), grams));
            foreach (var bought in match.Ingredients.Select(catalogue.ToBuy).Where(i => i.Aisle != Aisle.NotBought))
            {
                var isPiece = IsMeatOrFish(bought.Kind) && amount?.Unit == Unit.Piece;
                weighed.Add((new(bought.Id, bought.Kind), isPiece ? amount!.Value * GramsPerPiece : grams));
            }
        }

        var heaviestFirst = weighed.Where(w => w.Grams > 0).OrderByDescending(w => w.Grams).ToList();
        return heaviestFirst.Where(w => IsMeatOrFish(w.Main.Kind) && w.Grams >= LeastGrams)
            .Concat(heaviestFirst).Select(w => w.Main).FirstOrDefault();
    }

    private static bool IsMeatOrFish(IngredientKind? kind) => kind is IngredientKind.Meat or IngredientKind.Fish;
}
