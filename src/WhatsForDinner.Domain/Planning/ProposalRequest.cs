using WhatsForDinner.Domain.Households;
using WhatsForDinner.Domain.Recipes;

namespace WhatsForDinner.Domain.Planning;

/// <summary>Everything the proposals of a week depend on. Recipes are all that may be proposed, also those of the menu.</summary>
public sealed record ProposalRequest(
    IsoWeek Week, Household Household, IngredientCatalogue Catalogue, WeekMenu? Menu, IReadOnlyList<Recipe> Recipes)
{
    public IReadOnlyList<DishWish> Mix { get; init; } = [];

    /// <summary>Recipe ids of dishes that stay picked as long as they may be proposed.</summary>
    public IReadOnlyList<Guid> Kept { get; init; } = [];

    /// <summary>By recipe id; a recipe without an entry is new to the household.</summary>
    public IReadOnlyDictionary<Guid, RecipeHistory> History { get; init; } = new Dictionary<Guid, RecipeHistory>();

    /// <summary>Ids of the ingredients in the pantry.</summary>
    public IReadOnlySet<string> AtHome { get; init; } = new HashSet<string>();
}
