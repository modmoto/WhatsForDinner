using WhatsForDinner.Domain.Common;

namespace WhatsForDinner.Domain.Recipes;

public sealed record RecipeStep
{
    public RecipeStep(string? text, string? picture)
    {
        var trimmed = text?.Trim() ?? "";
        if (trimmed.Length == 0) throw new DomainException(DomainError.StepTextMissing);
        (Text, Picture) = (trimmed, picture);
    }

    /// <summary>Plain text without markup.</summary>
    public string Text { get; }

    /// <summary>File name in the recipe's folder.</summary>
    public string? Picture { get; }
}
