using WhatsForDinner.Domain.Recipes;

namespace WhatsForDinner.Domain.Planning;

public sealed record PlannedDish(Guid RecipeId, int Servings);

/// <summary>What a household cooks in a week, and what it can swap from.</summary>
public sealed class WeekPlan
{
    private WeekPlan(Guid householdId, IsoWeek week, IReadOnlyList<DishWish> mix, IReadOnlyList<Guid> proposals,
        IReadOnlyList<PlannedDish> dishes, IReadOnlyList<DishWish> unfilledWishes) =>
        (HouseholdId, Week, Mix, Proposals, Dishes, UnfilledWishes) =
        (householdId, week, mix, proposals, dishes, unfilledWishes);

    public Guid HouseholdId { get; }
    public IsoWeek Week { get; }

    public IReadOnlyList<DishWish> Mix { get; }

    /// <summary>Recipe ids in the order to show, the dishes picked first at the start.</summary>
    public IReadOnlyList<Guid> Proposals { get; }

    /// <summary>Picked to be cooked.</summary>
    public IReadOnlyList<PlannedDish> Dishes { get; }

    /// <summary>Wishes of the mix no proposal could fulfil.</summary>
    public IReadOnlyList<DishWish> UnfilledWishes { get; }

    /// <summary>A new plan with the dishes already picked, so a week nobody touches is complete.</summary>
    public static WeekPlan Create(ProposalRequest request)
    {
        var proposals = Planning.Proposals.For(request);
        var servings = request.Household.Settings.DefaultServings;
        return new WeekPlan(request.Household.Id, request.Week, [.. request.Mix],
            [.. proposals.Picked.Concat(proposals.Others).Select(r => r.Id)],
            [.. proposals.Picked.Select(r => new PlannedDish(r.Id, servings))],
            proposals.UnfilledWishes);
    }
}
