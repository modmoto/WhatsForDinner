using WhatsForDinner.Domain.Recipes;

namespace WhatsForDinner.Domain.Planning;

/// <summary>The dishes proposed for a week, the picked ones first.</summary>
public sealed record Proposals(
    IReadOnlyList<Recipe> Picked, IReadOnlyList<Recipe> Others, IReadOnlyList<DishWish> UnfilledWishes)
{
    /// <summary>
    /// Picks the dishes of the week, wishes first and varied, and puts the others behind by score. Limits of variety
    /// give way before a place stays empty.
    /// </summary>
    public static Proposals For(ProposalRequest request)
    {
        var settings = request.Household.Settings;
        var candidates = CandidatesOf(request);

        List<Candidate> kept =
        [
            .. request.Kept.Select(id => candidates.Find(c => c.Recipe.Id == id)).OfType<Candidate>()
                .Take(settings.DishesPerWeek),
        ];
        var open = new WishSeating(kept, request.Mix, kept.Count, settings.DishesPerWeek).Unfilled;
        var wishes = new WishSeating(
            [.. candidates.Except(kept)], open, settings.DishesPerWeek - kept.Count, settings.DishesPerWeek, kept);
        List<Candidate> picked = [.. kept, .. wishes.Dishes];
        while (picked.Count < settings.DishesPerWeek
               && Variety.BestPick(candidates.Except(picked), picked, settings.DishesPerWeek) is { } next)
            picked.Add(next);

        // without a menu there still have to be the dishes of the week
        var count = settings.ProposalCount ?? Math.Max(request.Menu?.Entries.Count ?? 0, settings.DishesPerWeek);
        var others = Variety.ByScore(candidates.Except(picked), settings.DishesPerWeek).Take(count - picked.Count);
        return new Proposals(
            [.. picked.Select(c => c.Recipe)], [.. others.Select(c => c.Recipe)], wishes.Unfilled);
    }

    /// <summary>
    /// Ids of all recipes that may be proposed, in no particular order. The pantry has no say in which one of the same
    /// name it is.
    /// </summary>
    internal static IEnumerable<Guid> SuitableFor(ProposalRequest request) =>
        CandidatesOf(request with { AtHome = new HashSet<string>() }).Select(c => c.Recipe.Id);

    /// <summary>Best first; what is equally good keeps the order of the menu.</summary>
    private static List<Candidate> CandidatesOf(ProposalRequest request)
    {
        var (household, catalogue) = (request.Household, request.Catalogue);
        var places = (request.Menu?.Entries ?? []).Select(e => e.RecipeId).OfType<Guid>().Distinct()
            .Index().ToDictionary(e => e.Item, e => e.Index);
        // blocked is the dish, so also its other versions
        var blocked = request.Recipes
            .Where(r => request.History.GetValueOrDefault(r.Id, RecipeHistory.None).IsBlocked)
            .Select(r => Dish.NameOf(r.Content.Name)).ToHashSet();
        List<Candidate> all =
        [
            .. request.Recipes
                .Where(r => r.IsVisibleTo(household.Id))
                // the household may choose an own recipe without a picture
                .Where(r => r.Content.IsComplete || request.Kept.Contains(r.Id))
                // a dish of the week rated badly after cooking stays where it is
                .Where(r => request.History.GetValueOrDefault(r.Id, RecipeHistory.None).Rating is null or > 2
                            || request.Kept.Contains(r.Id))
                .Where(r => !blocked.Contains(Dish.NameOf(r.Content.Name)) || request.Kept.Contains(r.Id))
                .Where(r => household.DietProfile.Allows(r.Content, catalogue))
                .OrderBy(r => places.GetValueOrDefault(r.Id, int.MaxValue))
                .Select(r => new Candidate(r, request, places.ContainsKey(r.Id)))
                .OrderByDescending(c => c.Score).ThenByDescending(c => c.StaplesAtHome)
                .DistinctBy(c => c.Recipe.Id),
        ];
        // of the versions of a dish, the ones that are kept win
        var names = all.Where(c => request.Kept.Contains(c.Recipe.Id)).Select(c => Dish.NameOf(c.Recipe.Content.Name))
            .ToHashSet();
        return
        [
            .. all.Where(c => request.Kept.Contains(c.Recipe.Id) || names.Add(Dish.NameOf(c.Recipe.Content.Name))),
        ];
    }
}
