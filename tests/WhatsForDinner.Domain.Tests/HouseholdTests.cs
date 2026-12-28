using WhatsForDinner.Domain.Common;
using WhatsForDinner.Domain.Households;
using WhatsForDinner.Domain.Planning;

namespace WhatsForDinner.Domain.Tests;

public class HouseholdTests
{
    [Fact]
    public void A_new_household_has_its_creator_and_the_default_settings()
    {
        var household = Household.Create("anna");

        Assert.Equal([new Member("anna", null)], household.Members);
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

    [Fact]
    public void Refuses_a_mix_that_cannot_be_planned()
    {
        Assert.Equal(DomainError.MixTooLong, Assert.Throws<DomainException>(
            () => new HouseholdSettings(3, 2, null, [.. Enumerable.Repeat(DishWish.Meat, 15)])).Error);
        Assert.Equal(DomainError.DishWishUnknown, Assert.Throws<DomainException>(
            () => new HouseholdSettings(3, 2, null, [(DishWish)99])).Error);
    }

    private static readonly DateTimeOffset Now = new(2026, 12, 24, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void An_invitation_works_once()
    {
        var household = Household.Create("anna");
        var (code, _) = household.Invite(Now);

        household.Join(code, new Member("ben", "Ben"), Now.AddDays(6));

        Assert.True(household.IsMember("ben"));
        Assert.Equal(DomainError.InvitationInvalid, Assert.Throws<DomainException>(
            () => household.Join(code, new Member("cleo", null), Now)).Error);
    }

    [Fact]
    public void An_invitation_ends_after_seven_days()
    {
        var household = Household.Create("anna");
        var (code, invitation) = household.Invite(Now);

        Assert.Equal(Now.AddDays(7), invitation.ExpiresAt);
        Assert.NotEqual(code, invitation.CodeHash);
        Assert.Equal(DomainError.InvitationInvalid, Assert.Throws<DomainException>(
            () => household.Join(code, new Member("ben", null), Now.AddDays(7))).Error);
    }

    [Fact]
    public void A_member_cannot_join_again_and_keeps_the_invitation_for_others()
    {
        var household = Household.Create("anna");
        var (code, _) = household.Invite(Now);

        Assert.Equal(DomainError.AlreadyMember, Assert.Throws<DomainException>(
            () => household.Join(code, new Member("anna", null), Now)).Error);
        Assert.Single(household.Invitations);
    }

    [Theory]
    [InlineData("anna", DomainError.CannotRemoveYourself)]
    [InlineData("cleo", DomainError.MemberUnknown)]
    public void Refuses_to_remove(string userId, DomainError error) => Assert.Equal(error,
        Assert.Throws<DomainException>(() => Household.Create("anna").Remove(userId, "anna")).Error);

    [Fact]
    public void A_missing_name_keeps_the_known_one()
    {
        var household = Household.Create("anna", "Anna");

        Assert.False(household.Rename("anna", null));
        Assert.True(household.Rename("anna", "Anni"));
        Assert.Equal("Anni", household.Members[0].Name);
    }

    [Theory]
    [InlineData(null, 0, false, null)]
    [InlineData(null, 0, true, RecipeBadge.New)]
    [InlineData(null, 1, true, null)]
    [InlineData(3, 1, false, null)]
    [InlineData(4, 0, true, null)]
    public void A_card_has_the_most_telling_badge(int? rating, int cooked, bool isNewInMenu, RecipeBadge? badge)
    {
        var record = new RecipeRecord(Guid.NewGuid(), Guid.NewGuid())
        {
            Rating = rating,
            Past = [.. Enumerable.Repeat(new PastDish(new(2026, 50), false), cooked)],
        };

        Assert.Equal(badge, record.Badge(isNewInMenu));
    }

    [Fact]
    public void A_merge_into_what_is_merged_follows_it_and_never_makes_a_circle()
    {
        var household = Household.Create("anna");
        household.Merge("shallot", "red-onion");

        Assert.Equal("onion", household.Merge("red-onion", "onion"));
        Assert.Equal("onion", household.Merges["shallot"]);
        Assert.Equal("onion", household.Merge("leek", "shallot"));
        Assert.Equal(DomainError.MergeNotPossible,
            Assert.Throws<DomainException>(() => household.Merge("onion", "shallot")).Error);
    }
}
