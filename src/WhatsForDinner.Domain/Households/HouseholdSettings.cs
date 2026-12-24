using WhatsForDinner.Domain.Common;
using WhatsForDinner.Domain.Planning;

namespace WhatsForDinner.Domain.Households;

public sealed record HouseholdSettings
{
    public const int MaxDishesPerWeek = 14;
    public const int MaxServings = 8;

    public static readonly HouseholdSettings Default = new(dishesPerWeek: 3, defaultServings: 2, proposalCount: null);

    public HouseholdSettings(
        int dishesPerWeek, int defaultServings, int? proposalCount, IReadOnlyList<DishWish>? mix = null)
    {
        if (dishesPerWeek is < 1 or > MaxDishesPerWeek) throw new DomainException(DomainError.DishesPerWeekOutOfRange);
        if (defaultServings is < 1 or > MaxServings) throw new DomainException(DomainError.ServingsOutOfRange);
        if (proposalCount < dishesPerWeek) throw new DomainException(DomainError.FewerProposalsThanDishes);
        (DishesPerWeek, DefaultServings, ProposalCount) = (dishesPerWeek, defaultServings, proposalCount);
        Mix = DishWishes.Checked(mix ?? []);
    }

    public int DishesPerWeek { get; }
    public int DefaultServings { get; }

    /// <summary>Null: as many as the menu of the week has.</summary>
    public int? ProposalCount { get; }

    /// <summary>The wishes of every week that has none of its own.</summary>
    public IReadOnlyList<DishWish> Mix { get; }
}
