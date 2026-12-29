using WhatsForDinner.Domain.Common;

namespace WhatsForDinner.Domain.Recipes;

/// <summary>What an ingredient is made of; a mixture counts as its strictest part, broth and gelatine as meat.</summary>
public enum IngredientKind
{
    /// <summary>Everything without an animal in it, also salt and water.</summary>
    Plant,

    /// <summary>From a living animal: milk, eggs, honey.</summary>
    OtherAnimal,

    /// <summary>Also shellfish and sauces made of fish.</summary>
    Fish,

    Meat,
}

/// <summary>Where the shop has it, in the order one walks through.</summary>
public enum Aisle
{
    /// <summary>Fruit, vegetables, potatoes, fresh herbs.</summary>
    Produce,

    /// <summary>Bread, rolls, wraps.</summary>
    Bakery,

    /// <summary>Fresh meat and sausages.</summary>
    Meat,

    /// <summary>Fresh fish and seafood.</summary>
    Fish,

    /// <summary>Milk, cream, cheese, butter, eggs.</summary>
    Dairy,

    /// <summary>Tofu, meat substitutes, fresh pasta and dough, chilled dips.</summary>
    Chilled,

    Frozen,

    /// <summary>Dry pasta, rice, grains, dry pulses.</summary>
    PastaAndGrains,

    /// <summary>Tinned vegetables, pulses and fish, pickles, tomato paste, coconut milk.</summary>
    CansAndJars,

    /// <summary>Oil, vinegar, soy sauce, mustard, ketchup, curry paste, broth.</summary>
    SaucesAndOils,

    /// <summary>Salt, dried herbs, spices and their mixes.</summary>
    Spices,

    /// <summary>Flour, sugar, starch, nuts, seeds, dried fruit.</summary>
    Baking,

    /// <summary>Honey, jam, nut butter, cereals.</summary>
    Spreads,

    Snacks,

    /// <summary>Also wine and juice for cooking.</summary>
    Drinks,

    /// <summary>Never on a list, such as water.</summary>
    NotBought,
}

/// <summary>An ingredient as one buys it. Recipes name it in many ways, the catalogue knows which.</summary>
public sealed class Ingredient
{
    public Ingredient(string? id, string? name)
    {
        var trimmed = name?.Trim() ?? "";
        if (trimmed.Length == 0) throw new DomainException(DomainError.IngredientNameMissing);
        (Id, Name) = (id?.Trim() ?? "", trimmed);
    }

    /// <summary>Never changes, because pantries and diet profiles refer to it; the name may.</summary>
    public string Id { get; }

    /// <summary>What the shopping list says.</summary>
    public string Name { get; }

    /// <summary>Other names recipes use for it.</summary>
    public IReadOnlyList<string> Aliases { get; init; } = [];

    /// <summary>What one also calls it when looking for a dish, such as "Hackfleisch" for each kind of it.</summary>
    public IReadOnlyList<string> Groups { get; init; } = [];

    public required IngredientKind Kind { get; init; }
    public required Aisle Aisle { get; init; }

    /// <summary>What it usually contains; in doubt an allergen is listed.</summary>
    public IReadOnlyList<Allergen> Allergens { get; init; } = [];

    /// <summary>Bought in a pack that lasts for several dishes.</summary>
    public bool IsStaple { get; init; }

    /// <summary>Keeps long and many dishes use it, so it is worth having at home.</summary>
    public bool IsBasic { get => _isBasic; init => _isBasic = value; }

    private bool _isBasic;

    /// <summary>Content of a usual pack. Null: not known.</summary>
    public Amount? Pack { get; init; }

    /// <summary>Roughly, to compare spoons and ml with g. Null: they do not convert.</summary>
    public decimal? GramsPerMilliliter { get; init; }

    /// <summary>Roughly, to compare pieces and packs with g. Null: they do not convert.</summary>
    public decimal? GramsPerPiece { get; init; }

    /// <summary>Id of the ingredient to buy instead, because no shop has this one.</summary>
    public string? SubstituteId { get; init; }

    /// <summary>Parts of a spice mix one makes at home; empty for everything else.</summary>
    public IReadOnlyList<MixPart> Mix { get; init; } = [];

    /// <summary>Hardly anybody has it, so it is bought unless the pantry knows it.</summary>
    public bool IsRare { get; init; }

    /// <summary>Whether it is made at home; without a known part it is bought as its substitute.</summary>
    public bool IsMixed => Mix.Any(p => p.IngredientId is not null);

    /// <summary>How much an amount is in g, ml or another unit. Null: it does not convert.</summary>
    public decimal? In(Unit unit, Amount amount)
    {
        var converted = amount.Converted;
        if (converted.Unit == unit) return converted.Value;
        if (GramsPerPiece is { } weight)
        {
            if (unit == Unit.Gram && IsCounted(converted.Unit)) return converted.Value * weight;
            if (unit == Unit.Piece && converted.Unit == Unit.Gram) return converted.Value / weight;
            if (unit == Unit.Piece && converted.Unit == Unit.Pack) return converted.Value;
        }

        if (GramsPerMilliliter is not { } density) return null;
        return converted.Unit == Unit.Milliliter && unit == Unit.Gram ? converted.Value * density
            : converted.Unit == Unit.Gram && unit == Unit.Milliliter ? converted.Value / density
            : null;
    }

    private static bool IsCounted(Unit unit) => unit == Unit.Piece || unit == Unit.Pack;

    public bool CanBeBasic => IsSold && Pack is not null;

    public Ingredient AsBasic()
    {
        var copy = (Ingredient)MemberwiseClone();
        copy._isBasic = true;
        return copy;
    }

    /// <summary>Whether it can be merged: only what a shop sells itself.</summary>
    public bool IsSold => Aisle != Aisle.NotBought && SubstituteId is null && !IsMixed;

    /// <summary>What buying this instead of another one adds; a merge warns about it.</summary>
    public IReadOnlyList<Allergen> AllergensBeyond(Ingredient other) => [.. Allergens.Except(other.Allergens)];

    /// <summary>The strictest diet the other one suits and this does not. Null: none is lost.</summary>
    public Diet? DietLostAgainst(Ingredient other) => new[] { Diet.Vegan, Diet.Vegetarian }
        .Where(d => other.Suits(d) && !Suits(d)).Select(d => (Diet?)d).FirstOrDefault();

    public bool Suits(Diet diet) => diet switch
    {
        Diet.Vegan => Kind is IngredientKind.Plant,
        Diet.Vegetarian => Kind is IngredientKind.Plant or IngredientKind.OtherAnimal,
        _ => throw new ArgumentOutOfRangeException(nameof(diet)),
    };
}
