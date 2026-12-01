using WhatsForDinner.Domain.Common;
using WhatsForDinner.Domain.Greetings;

namespace WhatsForDinner.Domain.Tests;

public class GreetingTests
{
    [Fact]
    public void Greets_the_trimmed_name() =>
        Assert.Equal("Hello Anna!", Greeting.Create("  Anna ", GreetingSource.App, DateTimeOffset.UtcNow).Text);

    [Theory]
    [InlineData(null)]
    [InlineData("   ")]
    [InlineData("123456789012345678901234567890123456789012345678901")]
    public void Refuses_an_invalid_name(string? name) =>
        Assert.Throws<DomainException>(() => Greeting.Create(name, GreetingSource.App, DateTimeOffset.UtcNow));
}
