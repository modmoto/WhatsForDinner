using WhatsForDinner.Domain.Common;
using WhatsForDinner.Domain.Households;

namespace WhatsForDinner.Domain.Tests;

public class HouseholdTests
{
    [Fact]
    public void A_new_household_has_its_creator_and_the_default_settings()
    {
        var household = Household.Create("anna");

        Assert.Equal(["anna"], household.Members);
        Assert.Equal(3, household.Settings.DishesPerWeek);
        Assert.Equal(2, household.Settings.DefaultServings);
        Assert.Null(household.Settings.ProposalCount);
    }

    [Theory]
    [InlineData(0, 2, null, DomainError.DishesPerWeekOutOfRange)]
    [InlineData(15, 2, null, DomainError.DishesPerWeekOutOfRange)]
    [InlineData(3, 0, null, DomainError.ServingsOutOfRange)]
    [InlineData(3, 9, null, DomainError.ServingsOutOfRange)]
    [InlineData(3, 2, 2, DomainError.FewerProposalsThanDishes)]
    public void Refuses_invalid_settings(int dishes, int servings, int? proposals, DomainError expected) =>
        Assert.Equal(expected, Assert.Throws<DomainException>(
            () => new HouseholdSettings(dishes, servings, proposals)).Error);
}
