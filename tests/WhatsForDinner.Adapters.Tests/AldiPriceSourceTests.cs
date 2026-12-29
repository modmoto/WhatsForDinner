using System.Net;
using WhatsForDinner.Adapters.Aldi;
using WhatsForDinner.Domain.Recipes;

namespace WhatsForDinner.Adapters.Tests;

public class AldiPriceSourceTests
{
    /// <summary>Stands in for Aldi: no test asks the real site.</summary>
    private sealed class FakeAldi(HttpStatusCode status, string body) : HttpMessageHandler
    {
        public Uri? Asked { get; private set; }

        public string? As { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            (Asked, As) = (request.RequestUri, request.Headers.UserAgent.ToString());
            return Task.FromResult(new HttpResponseMessage(status) { Content = new StringContent(body) });
        }
    }

    [Fact]
    public async Task AsksForTheStoreAndReadsTheProducts()
    {
        var aldi = new FakeAldi(HttpStatusCode.OK, """
            {"data":[
              {"name":"Testmilch","sellingSize":"1 l","price":{"amountRelevant":95},
               "categories":[{"name":"Milchprodukte & Eier"}]},
              {"name":"Ohne Preis","sellingSize":null,"price":null}]}
            """);

        var found = await new AldiPriceSource(aldi, "TEST").SearchAsync("frische Milch");

        var product = Assert.Single(found);
        Assert.Equal(("Testmilch 1 l", 0.95m, Aisle.Dairy), (product.Name, product.Price, product.Aisle));
        Assert.Equal(new Amount(1000, Unit.Milliliter), product.Pack);
        Assert.Equal("WhatsForDinner/1.0", aldi.As);
        Assert.Contains("servicePoint=TEST&q=frische%20Milch", aldi.Asked!.AbsoluteUri);
    }

    [Fact]
    public async Task ARefusalIsAnError() =>
        await Assert.ThrowsAsync<HttpRequestException>(() =>
            new AldiPriceSource(new FakeAldi(HttpStatusCode.Forbidden, ""), "TEST").SearchAsync("Milch"));
}
