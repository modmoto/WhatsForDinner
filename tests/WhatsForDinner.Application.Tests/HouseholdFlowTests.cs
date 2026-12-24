using WhatsForDinner.Application.Households;
using WhatsForDinner.Application.Ports;
using WhatsForDinner.Domain.Common;
using WhatsForDinner.Domain.Households;
using WhatsForDinner.Domain.Planning;

namespace WhatsForDinner.Application.Tests;

public class HouseholdFlowTests
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;
    private readonly InMemoryHouseholdRepository _households = new();

    private EnterHousehold Enter => new(_households);
    private InviteToHousehold Invite => new(_households, new GetHousehold(_households), new SystemClock());
    private JoinHousehold Join => new(_households, new SystemClock());

    [Fact]
    public async Task Only_the_first_sign_in_creates_a_household()
    {
        var first = await Enter.ExecuteAsync("anna", ct: Ct);
        var second = await Enter.ExecuteAsync("anna", ct: Ct);

        Assert.Equal(first.Id, second.Id);
        Assert.Equal(1, _households.Count);
    }

    [Fact]
    public async Task Changed_settings_stay_in_the_own_household()
    {
        var anna = await Enter.ExecuteAsync("anna", ct: Ct);
        var ben = await Enter.ExecuteAsync("ben", ct: Ct);
        var get = new GetHousehold(_households);

        await new ChangeHouseholdSettings(_households, get).ExecuteAsync(anna.Id, 4, 3, 94, [DishWish.Fish, DishWish.Fish], Ct);

        Assert.Equal([DishWish.Fish, DishWish.Fish], (await get.ExecuteAsync(anna.Id, Ct)).Settings.Mix);

        Assert.Equal(94, (await get.ExecuteAsync(anna.Id, Ct)).Settings.ProposalCount);
        Assert.Null((await get.ExecuteAsync(ben.Id, Ct)).Settings.ProposalCount);
    }

    [Fact]
    public async Task Refuses_an_unknown_ingredient_unless_the_profile_already_has_it()
    {
        var anna = await Enter.ExecuteAsync("anna", ct: Ct);
        var change = new ChangeDietProfile(_households, new InMemoryIngredientRepository(), new GetHousehold(_households));

        Assert.Equal(DomainError.IngredientUnknown, (await Assert.ThrowsAsync<DomainException>(
            () => change.ExecuteAsync(anna.Id, new DietProfile(null, [], false, ["gone"]), Ct))).Error);

        anna.Change(new DietProfile(null, [], false, ["gone"]));
        await _households.SaveAsync(anna, Ct);
        var changed = await change.ExecuteAsync(anna.Id, new DietProfile(null, [], true, ["gone", "mint"]), Ct);

        Assert.Equal(["gone", "mint"], changed.DietProfile.NeverEat.Order());
    }

    [Fact]
    public async Task Who_joins_leaves_the_old_household_and_an_empty_one_is_deleted()
    {
        var anna = await Enter.ExecuteAsync("anna", "Anna", Ct);
        var old = await Enter.ExecuteAsync("ben", "Ben", Ct);
        var invitation = await Invite.ExecuteAsync(anna.Id, Ct);

        await Join.ExecuteAsync("ben", "Ben", invitation.Code, Ct);

        Assert.Equal(anna.Id, (await Enter.ExecuteAsync("ben", ct: Ct)).Id);
        Assert.Null(await _households.FindAsync(old.Id, Ct));
        Assert.Equal(["Anna", "Ben"], anna.Members.Select(m => m.Name));
    }

    [Fact]
    public async Task A_removed_person_gets_a_new_empty_household()
    {
        var anna = await Enter.ExecuteAsync("anna", ct: Ct);
        await Join.ExecuteAsync("ben", null, (await Invite.ExecuteAsync(anna.Id, Ct)).Code, Ct);

        await new RemoveMember(_households, new GetHousehold(_households)).ExecuteAsync(anna.Id, "anna", "ben", Ct);

        var fresh = await Enter.ExecuteAsync("ben", ct: Ct);
        Assert.NotEqual(anna.Id, fresh.Id);
        Assert.Single(fresh.Members);
    }

    [Fact]
    public async Task Refuses_an_unknown_code()
    {
        Assert.Equal(DomainError.InvitationInvalid,
            (await Assert.ThrowsAsync<DomainException>(() => Join.ExecuteAsync("ben", null, "nope", Ct))).Error);
        Assert.Equal(0, _households.Count);
    }
}
