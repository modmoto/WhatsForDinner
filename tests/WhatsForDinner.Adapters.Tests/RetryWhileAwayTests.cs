using System.Net;
using WhatsForDinner.Adapters.Files;

namespace WhatsForDinner.Adapters.Tests;

public class RetryWhileAwayTests
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static HttpClient Client(Answers answers) =>
        new(new RetryWhileAwayHandler(TimeSpan.Zero, 3) { InnerHandler = answers });

    [Fact]
    public async Task A_request_is_sent_again_with_its_content_until_the_app_is_back()
    {
        var answers = new Answers(HttpStatusCode.BadGateway, null, HttpStatusCode.OK);

        var response = await Client(answers).PutAsync(
            "https://app.test/file", new StreamContent(new MemoryStream([1, 2])), Ct);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal([2, 2, 2], answers.Lengths);
    }

    [Fact]
    public async Task It_gives_up_after_the_last_attempt()
    {
        var answers = new Answers(HttpStatusCode.BadGateway, HttpStatusCode.BadGateway, HttpStatusCode.BadGateway);

        var response = await Client(answers).GetAsync("https://app.test/free", Ct);

        Assert.Equal(HttpStatusCode.BadGateway, response.StatusCode);
    }

    /// <summary>One answer per request; null: nobody is listening.</summary>
    private sealed class Answers(params HttpStatusCode?[] statuses) : HttpMessageHandler
    {
        public List<int> Lengths { get; } = [];

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            var status = statuses[Lengths.Count];
            Lengths.Add(request.Content is { } content ? (await content.ReadAsByteArrayAsync(ct)).Length : 0);
            return status is { } code ? new HttpResponseMessage(code) : throw new HttpRequestException("refused");
        }
    }
}
