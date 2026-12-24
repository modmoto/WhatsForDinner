using WhatsForDinner.Domain.Common;

namespace WhatsForDinner.Domain.Recipes;

/// <summary>Amount null: to taste.</summary>
public sealed record OwnIngredient(string? Name, decimal? Amount, string? Unit);

/// <summary>
/// What a household writes down for a recipe of its own. The amounts are for Servings. Allergens null: the household
/// does not say, which is not the same as none.
/// </summary>
public sealed record OwnRecipeDraft(
    string? Name, string? Headline, int Servings, int? Minutes, int? Calories, Diet? Diet,
    IReadOnlyList<OwnIngredient> Ingredients, IReadOnlyList<string> Steps, IReadOnlyList<Allergen>? Allergens)
{
    public const int MaxServings = 8;
    public const int MaxNameLength = 150;
    public const int MaxIngredientLength = 100;
    public const int MaxStepLength = 3000;
    public const int MaxIngredients = 60;
    public const int MaxSteps = 40;
    public const int MaxMinutes = 7 * 24 * 60;
    public const int MaxCalories = 10_000;
    public const decimal MaxAmount = 100_000;

    /// <summary>Ingredients and steps left completely empty are dropped.</summary>
    public RecipeContent ToContent(string? picture)
    {
        var headline = Headline?.Trim();
        if (Name?.Trim().Length > MaxNameLength || headline?.Length > MaxNameLength)
            throw new DomainException(DomainError.TextTooLong);
        if (Servings is < 1 or > MaxServings) throw new DomainException(DomainError.ServingsOutOfRange);
        if (Minutes is < 1 or > MaxMinutes) throw new DomainException(DomainError.CookingTimeOutOfRange);
        if (Calories is < 1 or > MaxCalories) throw new DomainException(DomainError.CaloriesOutOfRange);

        var ingredients = Ingredients
            .Where(i => !string.IsNullOrWhiteSpace(i.Name) || i.Amount is not null).ToList();
        var steps = Steps.Where(s => !string.IsNullOrWhiteSpace(s)).ToList();
        if (ingredients.Count > MaxIngredients || steps.Count > MaxSteps)
            throw new DomainException(DomainError.TooManyEntries);
        if (ingredients.Any(i => i.Name?.Trim().Length > MaxIngredientLength)
            || steps.Any(s => s.Trim().Length > MaxStepLength))
            throw new DomainException(DomainError.TextTooLong);

        return new RecipeContent(Name)
        {
            Headline = string.IsNullOrEmpty(headline) ? null : headline,
            Picture = picture,
            CookingTime = Minutes is { } minutes ? TimeSpan.FromMinutes(minutes) : null,
            CaloriesPerServing = Calories,
            Diet = Diet,
            Ingredients = [.. ingredients.Select(ToIngredient)],
            Steps = [.. steps.Select(s => new RecipeStep(s, null))],
            Allergens = Allergens is null ? null : new RecipeAllergens(Allergens, [], false),
        };
    }

    /// <summary>For changing a recipe again.</summary>
    public static OwnRecipeDraft Of(RecipeContent content)
    {
        var servings = content.Ingredients.SelectMany(i => i.Amounts.Keys).DefaultIfEmpty(2).First();
        return new OwnRecipeDraft(content.Name, content.Headline, servings, (int?)content.CookingTime?.TotalMinutes,
            content.CaloriesPerServing, content.Diet,
            [
                .. content.Ingredients.Select(i => i.Amounts.TryGetValue(servings, out var amount)
                    ? new OwnIngredient(i.Name, amount.Value, amount.Unit.Code)
                    : new OwnIngredient(i.Name, null, null)),
            ],
            [.. content.Steps.Select(s => s.Text)],
            content.Allergens is { } a ? [.. a.Contained.Order()] : null);
    }

    private RecipeIngredient ToIngredient(OwnIngredient ingredient)
    {
        var amounts = new Dictionary<int, Amount>();
        if (ingredient.Amount is { } value)
        {
            var unit = Unit.Of(ingredient.Unit);
            if (!unit.IsKnown) throw new DomainException(DomainError.UnitUnknown);
            if (value > MaxAmount) throw new DomainException(DomainError.IngredientAmountTooLarge);
            amounts[Servings] = new Amount(value, unit);
        }

        return new RecipeIngredient(ingredient.Name, amounts);
    }
}
