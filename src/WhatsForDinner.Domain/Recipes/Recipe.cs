namespace WhatsForDinner.Domain.Recipes;

public abstract record RecipeSource;

/// <summary>
/// Synced from HelloFresh, visible to everyone. Replaced: the source now shows a different dish under this id, which is
/// a recipe of its own; this one stays as the household knows it.
/// </summary>
public sealed record HelloFreshSource(string RecipeId, bool IsReplaced = false) : RecipeSource;

/// <summary>Written by a household, visible only to it.</summary>
public sealed record HouseholdSource(Guid HouseholdId) : RecipeSource;

public sealed class Recipe
{
    private Recipe(Guid id, RecipeSource source, RecipeContent content) =>
        (Id, Source, Content) = (id, source, content);

    public Guid Id { get; }
    public RecipeSource Source { get; }
    public RecipeContent Content { get; private set; }

    public static Recipe Create(RecipeSource source, RecipeContent content) => new(Guid.NewGuid(), source, content);

    /// <summary>For the persistence adapter.</summary>
    public static Recipe Restore(Guid id, RecipeSource source, RecipeContent content) => new(id, source, content);

    public bool IsVisibleTo(Guid householdId) => Source is not HouseholdSource own || own.HouseholdId == householdId;

    public void Change(RecipeContent content) => Content = content;

    public Recipe AsReplaced() => Restore(Id, ((HelloFreshSource)Source) with { IsReplaced = true }, Content);

    public IReadOnlyList<ScaledIngredient> IngredientsFor(int servings) =>
        [.. Content.Ingredients.Select(i => new ScaledIngredient(i.Name, i.For(servings)))];
}
