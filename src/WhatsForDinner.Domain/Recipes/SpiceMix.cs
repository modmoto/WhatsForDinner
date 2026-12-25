namespace WhatsForDinner.Domain.Recipes;

/// <summary>One part of a spice mix. IngredientId null: the catalogue does not know it.</summary>
public sealed record MixPart(string Name, string? IngredientId);

/// <summary>What an ingredient of a recipe takes of one ingredient at home. Amount null: to taste.</summary>
public sealed record Need(Ingredient Ingredient, Amount? Amount);
