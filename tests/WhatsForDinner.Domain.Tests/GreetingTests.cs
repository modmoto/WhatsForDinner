using WhatsForDinner.Domain.Common;
using WhatsForDinner.Domain.Greetings;

namespace WhatsForDinner.Domain.Tests;

public class GreetingTests
{
    [Fact]
    public void Keeps_the_trimmed_name() =>
        Assert.Equal("Anna", Greeting.Create("  Anna ", GreetingSource.App, DateTimeOffset.UtcNow).Name);

    [Theory]
    [InlineData(null, DomainError.GreetingNameMissing)]
    [InlineData("   ", DomainError.GreetingNameMissing)]
    [InlineData("123456789012345678901234567890123456789012345678901", DomainError.GreetingNameTooLong)]
    public void Refuses_an_invalid_name(string? name, DomainError expected) =>
        Assert.Equal(expected, Assert.Throws<DomainException>(
            () => Greeting.Create(name, GreetingSource.App, DateTimeOffset.UtcNow)).Error);
}
