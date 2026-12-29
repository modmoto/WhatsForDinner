using WhatsForDinner.Adapters.Edeka;
using WhatsForDinner.Domain.Recipes;

namespace WhatsForDinner.Adapters.Tests;

public class PriceSourceTests
{
    [Fact]
    public void ReadsEdekaProducts()
    {
        var product = Assert.Single(EdekaPriceSource.Parse("""
            <div class="product-box col-6" role="listitem">
                <a href="https://shop.test/Obst-Gemuese-EDEKA/Gemuese/x.html" title="x">
                <img loading="lazy" src="x.webp" alt="Testmilch 3,5 % 500 ml " class="img-fluid">
                <div class="pricewrap"><p class="mb-0"><span tabindex="0">1,09€</span></p></div>
                <div class="pricePerUnit">2,18 €/l</div>
            </div>
            """));

        Assert.Equal(("Testmilch 3,5 % 500 ml", 1.09m, Aisle.Produce), (product.Name, product.Price, product.Aisle));
    }

    [Fact]
    public void TellsTheWeightOfLooseGoodsFromTheirPricePerKilogram()
    {
        var product = Assert.Single(EdekaPriceSource.Parse("""
            <div class="product-box col-6" role="listitem">
                <img src="x.webp" alt="Testkarotten lose" class="img-fluid">
                <div class="pricewrap"><p><span>0,22€</span></p></div>
                <div class="pricePerUnit">2,20 €/<span aria-label="pro Kilogramm">kg</span></div>
            </div>
            """));

        Assert.Equal(new Amount(100, Unit.Gram), product.Pack);
    }
}
