using WhatsForDinner.Domain.Recipes;
using WhatsForDinner.Domain.Shopping;

namespace WhatsForDinner.Domain.Tests;

public class NoteLinesTests
{
    [Fact]
    public void Offers_only_the_difference_to_what_the_note_holds()
    {
        var list = new ShoppingList(
        [
            Item("new", new Amount(1, Unit.Piece)),
            Item("same", new Amount(200, Unit.Gram)),
            Item("less", new Amount(100, Unit.Gram)),
            Item("grown", new Amount(300, Unit.Gram), new Amount(2, Unit.Piece)),
            Item("spoons", new Amount(2, Unit.Tablespoon)),
            Item("taste"),
            Item("ticked", new Amount(1, Unit.Piece)) with { Tick = TickState.HaveIt },
        ]);
        var sent = new Dictionary<string, IReadOnlyList<Amount>>
        {
            ["same"] = [new(200, Unit.Gram)],
            ["less"] = [new(200, Unit.Gram)],
            ["grown"] = [new(200, Unit.Gram), new(2, Unit.Piece)],
            ["spoons"] = [new(15, Unit.Milliliter)],
            ["taste"] = [],
        };

        var lines = list.NotInNote(sent);

        Assert.Equal(["new", "grown", "spoons"], lines.Select(l => l.Item.Key));
        Assert.Equal([false, true, true], lines.Select(l => l.IsMore));
        Assert.Equal([new Amount(100, Unit.Gram)], lines[1].Item.Amounts);
        Assert.Equal([new Amount(1, Unit.Tablespoon)], lines[2].Item.Amounts);
    }

    [Fact]
    public void Packs_of_an_empty_staple_are_a_line_of_their_own_and_only_once()
    {
        var oil = Item("oil", new Amount(500, Unit.Milliliter)) with { IsStaple = true, IsStockUp = true };
        var spoons = new Amount(3, Unit.Tablespoon);

        var line = Assert.Single(new ShoppingList([oil]).NotInNote(Sent([spoons])));

        Assert.False(line.IsMore);
        Assert.Equal(oil.Amounts, line.Item.Amounts);
        Assert.Empty(new ShoppingList([oil]).NotInNote(Sent(ShoppingList.HeldByNote([spoons], oil.Amounts))));

        static Dictionary<string, IReadOnlyList<Amount>> Sent(IReadOnlyList<Amount> amounts) => new() { ["oil"] = amounts };
    }

    [Fact]
    public void The_note_holds_the_most_it_ever_got_per_unit()
    {
        var held = ShoppingList.HeldByNote(
            [new(200, Unit.Gram), new(1, Unit.Tablespoon)], [new(100, Unit.Gram), new(2, Unit.Piece)]);

        Assert.Equal([new(200, Unit.Gram), new(15, Unit.Milliliter), new(2, Unit.Piece)], held);
    }

    private static ShoppingItem Item(string key, params Amount[] amounts) =>
        new(key, key, Aisle.Produce, false, amounts, amounts.Length == 0);
}
