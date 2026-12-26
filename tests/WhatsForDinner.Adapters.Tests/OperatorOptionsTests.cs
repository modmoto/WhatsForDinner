using WhatsForDinner.Adapters.Rest;

namespace WhatsForDinner.Adapters.Tests;

public sealed class OperatorOptionsTests
{
    private static OperatorOptions Complete() => new()
        { Name = "Erika Muster", Street = "Musterweg 1", City = "12345 Musterstadt", Email = "erika@example.org" };

    [Fact]
    public void The_phone_number_is_optional() => Assert.Equal("", Complete().ToDto()?.Phone);

    [Fact]
    public void An_incomplete_address_is_not_shown()
    {
        var options = Complete();
        options.Street = "";

        Assert.Null(options.ToDto());
    }
}
