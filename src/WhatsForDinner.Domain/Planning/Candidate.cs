using WhatsForDinner.Domain.Recipes;

namespace WhatsForDinner.Domain.Planning;

/// <summary>A recipe that may be proposed, with what decides about its place.</summary>
internal sealed class Candidate
{
    private const int InMenu = 3;
    private const int DueOwnRecipe = 4;
    private const int Favorite = 2;
    private const int Liked = 2;
    private const int RecentlyCooked = -8;
    private const int WeeksUntilCookedAgain = 6;
    private const int WeeksUntilOwnRecipeIsDue = 4;

    private readonly IngredientCatalogue _catalogue;

    public Candidate(Recipe recipe, ProposalRequest request, bool isInMenu)
    {
        (Recipe, _catalogue) = (recipe, request.Catalogue);
        var history = request.History.GetValueOrDefault(recipe.Id, RecipeHistory.None);
        var isOwn = recipe.Source is HouseholdSource;

        IsRecentlyCooked = IsWithin(WeeksUntilCookedAgain, history.LastCooked);
        Score = (isInMenu ? InMenu : 0)
            + (isOwn && !IsWithin(WeeksUntilOwnRecipeIsDue, history.LastProposed) ? DueOwnRecipe : 0)
            + (history.IsFavorite ? Favorite : 0)
            + (history.Rating >= 4 ? Liked : 0)
            + (IsRecentlyCooked ? RecentlyCooked : 0);
        StaplesAtHome = recipe.Content.Ingredients
            .SelectMany(i => request.Catalogue.Match(i.Name).Ingredients)
            .Select(request.Catalogue.ToBuy)
            .Where(i => i.IsStaple && request.AtHome.Contains(i.Id))
            .Distinct().Count();

        List<string> traits = [.. recipe.Content.Cuisines.Select(c => $"cuisine {c}")];
        if (MainIngredient.Of(recipe.Content, request.Catalogue) is { } main) traits.Add($"main {main.Key}");
        if (isOwn) traits.Add("own");
        Traits = traits;

        bool IsWithin(int weeks, IsoWeek? past) => past is { } week && request.Week.WeeksSince(week) <= weeks;
    }

    public Recipe Recipe { get; }
    public int Score { get; }
    public int StaplesAtHome { get; }
    public bool IsRecentlyCooked { get; }

    /// <summary>What only a few dishes of a week should have in common.</summary>
    public IReadOnlyList<string> Traits { get; }

    public bool Fulfils(DishWish wish) => wish.IsMetBy(Recipe.Content, _catalogue);
}
