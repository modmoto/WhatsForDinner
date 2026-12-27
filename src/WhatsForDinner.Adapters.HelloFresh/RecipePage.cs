using System.Xml;
using WhatsForDinner.Application.Ports;
using WhatsForDinner.Domain.Recipes;

namespace WhatsForDinner.Adapters.HelloFresh;

internal static class RecipePage
{
    private const string Images = "https://img.hellofresh.com";

    /// <summary>Null: the page is not a recipe.</summary>
    public static SourceRecipe? Parse(string html)
    {
        var recipe = PageData.Read<Payload>(html).Recipe;
        if (recipe is null) return null;
        if (string.IsNullOrWhiteSpace(recipe.RecipeId) || string.IsNullOrWhiteSpace(recipe.Name))
            throw new InvalidDataException("The recipe has no id or name.");

        var files = new List<SourceFile>();
        var picture = Image(files, "picture.jpg", recipe.ImagePath, 1200);
        string? card = null;
        if (Uri.TryCreate(recipe.CardLink, UriKind.Absolute, out var cardUrl)
            && HelloFreshRecipeSource.IsHelloFresh(cardUrl))
            files.Add(new SourceFile(card = "card.pdf", cardUrl));

        var steps = new List<RecipeStep>();
        foreach (var step in (recipe.Steps ?? []).OrderBy(s => s.Index))
        {
            var text = PlainText.FromHtml(step.InstructionsHtml ?? step.Instructions);
            if (text.Length == 0) continue;
            var image = step.Images?.FirstOrDefault();
            var title = string.IsNullOrWhiteSpace(image?.Caption) ? null : image.Caption.Trim();
            steps.Add(new RecipeStep(text, Image(files, $"step-{steps.Count + 1}.jpg", image?.Path, 800), title));
        }

        var content = new RecipeContent(recipe.Name)
        {
            Headline = string.IsNullOrWhiteSpace(recipe.Headline) ? null : recipe.Headline.Trim(),
            Picture = picture,
            Card = card,
            CookingTime = Duration(recipe.PrepTime),
            CaloriesPerServing = Calories(recipe.Nutrition),
            // only the card this app lays out itself shows the ingredients
            Ingredients = Ingredients(recipe, card is null ? files : null),
            Steps = steps,
            Utensils = Names(recipe.Utensils),
            Nutrition =
            [
                .. (recipe.Nutrition ?? [])
                    .Where(n => !string.IsNullOrWhiteSpace(n.Name) && n.Amount is >= 0 && n.Unit is not null)
                    .Select(n => new Domain.Recipes.Nutrient(n.Name!.Trim(), Math.Round((decimal)n.Amount!.Value, 2), n.Unit!)),
            ],
            Allergens = SourceAllergens.Read(recipe.Allergens),
            Diet = DietOf(recipe.Tags),
            Cuisines = Names(recipe.Cuisines),
            // the other tags are marketing and search engine labels
            Categories = Names([
                .. recipe.RecipeCollectionTags ?? [],
                .. (recipe.Tags ?? []).Where(t => t.DisplayLabel == true),
            ]),
        };

        return new SourceRecipe(recipe.RecipeId, content, files, recipe.UpdatedAt);
    }

    private static string? Image(
        List<SourceFile> files, string name, string? path, int width, string format = "f_jpg")
    {
        if (string.IsNullOrWhiteSpace(path) || !path.StartsWith('/')) return null;
        // converted whatever the original is, so the file name fits the content
        files.Add(new SourceFile(name, new Uri($"{Images}/{format},q_auto,w_{width}/hellofresh_s3{path}")));
        return name;
    }

    private static List<RecipeIngredient> Ingredients(Recipe recipe, List<SourceFile>? pictures)
    {
        var yields = (recipe.Yields ?? []).Where(y => y.Yields >= 1).DistinctBy(y => y.Yields).ToList();

        return
        [
            .. (recipe.Ingredients ?? [])
                .Where(i => !string.IsNullOrWhiteSpace(i.Name))
                .Select(ingredient =>
                {
                    var amounts = new Dictionary<int, Amount>();
                    foreach (var yield in yields)
                    {
                        var given = yield.Ingredients?.FirstOrDefault(a => a.Id == ingredient.Id);
                        if (Read(given) is { } amount) amounts[yield.Yields] = amount;
                    }

                    var picture = pictures is null ? null
                        : Image(pictures, $"ingredient-{ingredient.Id}.png", ingredient.ImagePath, 200, "f_png");
                    return new RecipeIngredient(ingredient.Name, amounts, picture);
                }),
        ];
    }

    /// <summary>Null: to taste.</summary>
    private static Amount? Read(YieldAmount? given)
    {
        if (given?.Amount is not { } raw || string.IsNullOrWhiteSpace(given.Unit)) return null;

        // the source has float noise such as 0.30000001192092896
        var value = Math.Round((decimal)raw, 3);
        if (value <= 0) return null;

        return given.Unit.Trim() switch
        {
            "nach Geschmack" => null,
            "g" => new Amount(value, Unit.Gram),
            "ml" => new Amount(value, Unit.Milliliter),
            "Esslöffel" => new Amount(value, Unit.Tablespoon),
            "Teelöffel" => new Amount(value, Unit.Teaspoon),
            "Stück" => new Amount(value, Unit.Piece),
            "Packung" => new Amount(value, Unit.Pack),
            "Zweig" => new Amount(value, Unit.Sprig),
            var other => new Amount(value, Unit.Of(other)),
        };
    }

    /// <summary>The preparation time; HelloFresh's total time is often missing or shorter.</summary>
    private static TimeSpan? Duration(string? iso8601)
    {
        if (string.IsNullOrWhiteSpace(iso8601)) return null;
        var duration = XmlConvert.ToTimeSpan(iso8601);
        return duration > TimeSpan.Zero ? duration : null;
    }

    private static int? Calories(List<Nutrient>? nutrition) =>
        nutrition?.FirstOrDefault(n => n.Unit == "kcal")?.Amount is > 0 and var kcal
            ? (int)Math.Round(kcal)
            : null;

    private static Diet? DietOf(List<Tag>? tags)
    {
        var types = (tags ?? []).Select(t => t.Type).ToHashSet();
        if (types.Contains("vegan")) return Diet.Vegan;
        return types.Contains("veggie") ? Diet.Vegetarian : null;
    }

    private static List<string> Names(IEnumerable<Named>? named) =>
    [
        .. (named ?? []).Select(n => n.Name?.Trim()).OfType<string>().Where(n => n.Length > 0).Distinct(),
    ];

    private sealed record Payload(Recipe? Recipe);

    // the page also has an "id", which carries the locale and is not the id the menu uses
    private sealed record Recipe(
        string? RecipeId,
        string? Name,
        string? Headline,
        string? ImagePath,
        string? CardLink,
        string? PrepTime,
        DateTimeOffset? UpdatedAt,
        List<Nutrient>? Nutrition,
        List<Named>? Utensils,
        List<Ingredient>? Ingredients,
        List<Yield>? Yields,
        List<Step>? Steps,
        List<SourceAllergen>? Allergens,
        List<Tag>? Tags,
        List<Named>? Cuisines,
        List<Named>? RecipeCollectionTags);

    private record Named(string? Name);

    private sealed record Tag(string? Type, string? Name, bool? DisplayLabel) : Named(Name);

    private sealed record Nutrient(string? Name, double? Amount, string? Unit);

    private sealed record Ingredient(string? Id, string? Name, string? ImagePath);

    private sealed record Yield(int Yields, List<YieldAmount>? Ingredients);

    private sealed record YieldAmount(string? Id, double? Amount, string? Unit);

    private sealed record Step(int Index, string? Instructions, string? InstructionsHtml, List<StepImage>? Images);

    private sealed record StepImage(string? Path, string? Caption);
}
