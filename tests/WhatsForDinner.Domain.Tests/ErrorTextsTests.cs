using WhatsForDinner.Domain.Common;
using WhatsForDinner.Web.Services;

namespace WhatsForDinner.Domain.Tests;

public class ErrorTextsTests
{
    [Fact]
    public void Every_error_code_has_its_own_text() =>
        Assert.All(Enum.GetNames<DomainError>(), code => Assert.NotEqual(ErrorTexts.Unknown, ErrorTexts.For(code)));

    [Fact]
    public void An_unknown_code_gets_the_general_text() => Assert.Equal(ErrorTexts.Unknown, ErrorTexts.For("Nope"));
}
