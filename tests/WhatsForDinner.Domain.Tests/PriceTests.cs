using WhatsForDinner.Domain.Prices;
using WhatsForDinner.Domain.Recipes;
using WhatsForDinner.Domain.Shopping;

namespace WhatsForDinner.Domain.Tests;

public class PriceTests
{
    [Theory]
    [InlineData("Passata 500 g", 500, "g")]
    [InlineData("H-Milch 1,5 % 1 l", 1000, "ml")]
    [InlineData("Speisekartoffeln 1,5 kg", 1500, "g")]
    [InlineData("Kokosmilch 6 x 100 ml", 600, "ml")]
    [InlineData("Eier 10 Stück", 10, "piece")]
    public void ReadsThePackFromTheName(string name, int value, string unit) =>
        Assert.Equal(new Amount(value, Unit.Of(unit)), PackSize.In(name));

    [Theory]
    [InlineData("Milch", "Frische Vollmilch 3,5 % 1 l", true)]
    [InlineData("Milch", "Frische Milch 1,5 % 1 l, fettarm", true)]
    [InlineData("Milch", "Kondensmilch 10 % 340 g", false)]
    [InlineData("Knoblauch", "Knoblauch Baguette 175 g", false)]
    [InlineData("Knoblauch", "Gouda mit Knoblauch 200 g", false)]
    [InlineData("Zwiebel", "Speisezwiebeln 1 kg", true)]
    [InlineData("Paprika", "Paprika rot 500 g", true)]
    [InlineData("Passierte Tomaten", "Tomaten passiert 500 g", true)]
    public void KeepsOnlyTheIngredientItself(string wanted, string product, bool isIt) =>
        Assert.Equal(isIt, ProductMatch.Of([wanted], [ShopProduct.Of(product, 1)]).Count == 1);

    [Fact]
    public void LeavesOutWhatTheShopHasInAnotherAisle()
    {
        ShopProduct[] found =
        [
            ShopProduct.Of("Bio Zitronen", 0.5m, Aisle.Produce), ShopProduct.Of("Eistee Zitrone", 0.4m, Aisle.Drinks),
        ];

        Assert.Equal("Bio Zitronen", Assert.Single(ProductMatch.Of(["Zitrone"], found, Aisle.Produce)).Name);
        Assert.Single(ProductMatch.Of(["Rinderhackfleisch"], [ShopProduct.Of("Rinder Hackfleisch", 5)], Aisle.Meat));
    }

    [Fact]
    public void ComparesWhatTheNeededPacksCost()
    {
        ShoppingItem milk = new("name:milch", "Milch", null, false, [new(1500, Unit.Milliliter)], false);
        ShoppingItem salt = new("name:salz", "Salz", null, false, [], true);
        var comparison = PriceComparison.For([milk, salt], new IngredientCatalogue([]),
        [
            new Offer(Shop.Aldi, milk.Key, [ShopProduct.Of("Milch 1 l", 1.00m), ShopProduct.Of("Milch 2 l", 1.80m)]),
            new Offer(Shop.Edeka, milk.Key, [ShopProduct.Of("Milch 500 ml", 0.50m)]),
            new Offer(Shop.Edeka, salt.Key, [ShopProduct.Of("Salz 500 g", 0.40m)]),
        ]);

        Assert.Equal([Shop.Edeka, Shop.Aldi], comparison.Items[0].Quotes.Select(q => q.Shop));
        Assert.Equal(3, comparison.Items[0].Quotes[0].Packs);
        Assert.Equal(1.80m, comparison.Items[0].Quotes[1].Cost);
        Assert.Equal(1.90m, comparison.CheapestMix);
        Assert.Equal(["Salz"], comparison.Shops.Single(s => s.Shop == Shop.Aldi).Missing);
    }
}
