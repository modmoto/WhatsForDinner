using WhatsForDinner.Application.Households;
using WhatsForDinner.Domain.Common;
using WhatsForDinner.Domain.Households;
using WhatsForDinner.Domain.Planning;

namespace WhatsForDinner.Application.Tests;

public class HouseholdFlowTests
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;
    private readonly InMemoryHouseholdRepository _households = new();

    private EnterHousehold Enter => new(_households);

    [Fact]
    public async Task Only_the_first_sign_in_creates_a_household()
    {
        var first = await Enter.ExecuteAsync("anna", Ct);
        var second = await Enter.ExecuteAsync("anna", Ct);

        Assert.Equal(first.Id, second.Id);
        Assert.Equal(1, _households.Count);
    }

    [Fact]
    public async Task Changed_settings_stay_in_the_own_household()
    {
        var anna = await Enter.ExecuteAsync("anna", Ct);
        var ben = await Enter.ExecuteAsync("ben", Ct);
        var get = new GetHousehold(_households);

        await new ChangeHouseholdSettings(_households, get).ExecuteAsync(anna.Id, 4, 3, 94, [DishWish.Fish, DishWish.Fish], Ct);

        Assert.Equal([DishWish.Fish, DishWish.Fish], (await get.ExecuteAsync(anna.Id, Ct)).Settings.Mix);

        Assert.Equal(94, (await get.ExecuteAsync(anna.Id, Ct)).Settings.ProposalCount);
        Assert.Null((await get.ExecuteAsync(ben.Id, Ct)).Settings.ProposalCount);
    }

    [Fact]
    public async Task Refuses_an_unknown_ingredient_unless_the_profile_already_has_it()
    {
        var anna = await Enter.ExecuteAsync("anna", Ct);
        var change = new ChangeDietProfile(_households, new InMemoryIngredientRepository(), new GetHousehold(_households));

        Assert.Equal(DomainError.IngredientUnknown, (await Assert.ThrowsAsync<DomainException>(
            () => change.ExecuteAsync(anna.Id, new DietProfile(null, [], false, ["gone"]), Ct))).Error);

        anna.Change(new DietProfile(null, [], false, ["gone"]));
        await _households.SaveAsync(anna, Ct);
        var changed = await change.ExecuteAsync(anna.Id, new DietProfile(null, [], true, ["gone", "mint"]), Ct);

        Assert.Equal(["gone", "mint"], changed.DietProfile.NeverEat.Order());
    }
}
