using WhatsForDinner.Domain.Common;

namespace WhatsForDinner.Domain.Recipes;

public sealed record RecipeStep
{
    public RecipeStep(string? text, string? picture, string? title = null)
    {
        var trimmed = text?.Trim() ?? "";
        if (trimmed.Length == 0) throw new DomainException(DomainError.StepTextMissing);
        (Text, Picture, Title) = (trimmed, picture, title);
    }

    /// <summary>Plain text without markup.</summary>
    public string Text { get; }

    public string? Title { get; }

    /// <summary>File name in the recipe's folder.</summary>
    public string? Picture { get; }
}
