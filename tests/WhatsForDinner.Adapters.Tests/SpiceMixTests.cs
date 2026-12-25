using WhatsForDinner.Adapters.Ingredients;
using WhatsForDinner.Domain.Pantry;
using WhatsForDinner.Domain.Recipes;
using WhatsForDinner.Domain.Shopping;

namespace WhatsForDinner.Adapters.Tests;

public class SpiceMixTests
{
    private const string Catalogue = """
        {"id":"moon-salt","name":"Moon salt","kind":"Plant","aisle":"Spices","allergens":[],"staple":true,"pack":"500 g","gramsPerMl":1,"share":3}
        {"id":"pepper","name":"Pepper powder","kind":"Plant","aisle":"Spices","allergens":[],"mixNames":["Pepper"],"staple":true,"pack":"50 g","gramsPerMl":0.5}
        {"id":"fresh-pepper","name":"Pepper","kind":"Plant","aisle":"Produce","allergens":[]}
        {"id":"star-mix","name":"Gewürzmischung „Hello Star“","kind":"Plant","aisle":"Spices","allergens":[],"substitute":"pepper","pack":"4 g","gramsPerMl":0.5}
        """;

    private static readonly IReadOnlyList<SpiceMixText> Mixes = SpiceMixFile.Read("""
        # Mixes

        - Hello Star (Hello Comet)
          * Gewürze (*Moon salt*, Pepper), Stardust (Sugar, Maltodextrin), 10% Moon salt, Maltodextrin
          * Alternative: [Shop](https://example.org)

        - Hello Nothing
        """);

    [Fact]
    public void Reads_names_and_parts_and_leaves_out_the_rest()
    {
        var mix = Assert.Single(Mixes);

        Assert.Equal(["Hello Star", "Hello Comet"], mix.Names);
        Assert.Equal(["Moon salt", "Pepper", "Stardust", "Moon salt"], mix.Parts);
    }

    [Fact]
    public void A_mix_is_split_by_the_shares_of_its_parts()
    {
        var catalogue = IngredientFile.Read(Catalogue, Mixes);

        var needed = catalogue.Needed(new("Gewürzmischung „Hello Star“", new(10, Unit.Gram)))!;

        // 3 : 1 : 1 of 10 g, the unknown part takes its share and is not bought
        Assert.Equal(["moon-salt", "pepper"], needed.Select(n => n.Ingredient.Id));
        Assert.Equal([new Amount(6, Unit.Milliliter), new Amount(4, Unit.Milliliter)], needed.Select(n => n.Amount!));
        Assert.Equal(["Moon salt", "Pepper powder", "Stardust"],
            catalogue.Mixture(new("Gewürzmischung „Hello Star“", null)).Select(s => s.Name));
    }

    [Fact]
    public void A_mix_the_list_does_not_have_is_bought_as_its_substitute() =>
        Assert.Equal(["pepper"],
            IngredientFile.Read(Catalogue).ToBuy("Gewürzmischung „Hello Star“")!.Select(i => i.Id));

    [Fact]
    public void The_shipped_list_fills_the_mixes() =>
        Assert.True(IngredientFile.ReadShipped().All.Count(i => i.Mix.Count(p => p.IngredientId is not null) >= 3) >= 18);

    [Fact]
    public void The_shopping_list_has_the_parts_and_asks_to_buy_the_rare_ones()
    {
        var catalogue = IngredientFile.ReadShipped();

        var list = ShoppingList.For([new("Gewürzmischung „Hello Mezze“", new(4, Unit.Gram))], catalogue,
            new Dictionary<string, WeekStock>(), new Dictionary<string, Tick>());

        Assert.Equal(["chiliflocken", "knoblauchpulver", "kreuzkuemmel", "tomatenpulver"],
            list.Items.Select(i => i.Key).Order());
        Assert.Equal("tomatenpulver", Assert.Single(list.ToOrder).Key);
    }
}
