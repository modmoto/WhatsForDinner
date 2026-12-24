using WhatsForDinner.Application.Households;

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

        await new ChangeHouseholdSettings(_households, get).ExecuteAsync(anna.Id, 4, 3, 94, Ct);

        Assert.Equal(94, (await get.ExecuteAsync(anna.Id, Ct)).Settings.ProposalCount);
        Assert.Null((await get.ExecuteAsync(ben.Id, Ct)).Settings.ProposalCount);
    }
}
