using WhatsForDinner.Application.Ports;
using WhatsForDinner.Application.Recipes;

namespace WhatsForDinner.Application.Tests;

public class RecipeFileLinksTests
{
    private readonly Clock _clock = new() { Now = new(2026, 1, 5, 10, 40, 0, TimeSpan.Zero) };
    private readonly RandomLinkKey _key = new();
    private readonly Guid _recipe = Guid.NewGuid();
    private readonly RecipeFileLinks _links;

    public RecipeFileLinksTests() => _links = new(_clock, _key);

    [Fact]
    public void A_ticket_is_valid_for_its_file_only()
    {
        var ticket = _links.Sign(_recipe, "card.pdf");

        Assert.True(_links.IsValid(_recipe, "card.pdf", ticket.Expires, ticket.Signature));
        Assert.False(_links.IsValid(_recipe, "picture.jpg", ticket.Expires, ticket.Signature));
        Assert.False(_links.IsValid(Guid.NewGuid(), "card.pdf", ticket.Expires, ticket.Signature));
        Assert.False(_links.IsValid(_recipe, "card.pdf", ticket.Expires + 3600, ticket.Signature));
        Assert.False(_links.IsValid(_recipe, "card.pdf", ticket.Expires, ""));
        Assert.False(new RecipeFileLinks(_clock, new RandomLinkKey()).IsValid(_recipe, "card.pdf", ticket.Expires, ticket.Signature));
    }

    [Fact]
    public void A_ticket_expires_after_one_to_two_hours()
    {
        var ticket = _links.Sign(_recipe, "card.pdf");

        _clock.Now += TimeSpan.FromMinutes(79);
        Assert.True(_links.IsValid(_recipe, "card.pdf", ticket.Expires, ticket.Signature));

        _clock.Now += TimeSpan.FromMinutes(1);
        Assert.False(_links.IsValid(_recipe, "card.pdf", ticket.Expires, ticket.Signature));
    }

    [Fact]
    public void A_picture_keeps_its_link_for_days()
    {
        var first = _links.Sign(_recipe, "picture.jpg");
        _clock.Now += TimeSpan.FromDays(1);

        Assert.Equal(first, _links.Sign(_recipe, "picture.jpg"));
        _clock.Now += TimeSpan.FromDays(6);
        Assert.True(_links.IsValid(_recipe, "picture.jpg", first.Expires, first.Signature));
    }

    [Fact]
    public void The_link_stays_the_same_within_an_hour()
    {
        var first = _links.Sign(_recipe, "card.pdf");
        _clock.Now += TimeSpan.FromMinutes(19);

        Assert.Equal(first, _links.Sign(_recipe, "card.pdf"));
    }

    private sealed class Clock : IClock
    {
        public DateTimeOffset Now { get; set; }
    }
}
