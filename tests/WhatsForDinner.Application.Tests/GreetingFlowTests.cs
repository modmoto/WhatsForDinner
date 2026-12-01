using WhatsForDinner.Application.Ports;
using WhatsForDinner.Application.UseCases;

namespace WhatsForDinner.Application.Tests;

public class GreetingFlowTests
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;
    private readonly InMemoryGreetingRepository _greetings = new();

    [Fact]
    public async Task Said_hello_is_listed()
    {
        await new SayHello(_greetings, new SystemClock()).ExecuteAsync("Anna", Ct);

        var listed = await new ListGreetings(_greetings).ExecuteAsync(Ct);

        Assert.Equal("Hello Anna!", Assert.Single(listed).Text);
    }

    [Fact]
    public async Task Syncing_twice_adds_nothing_twice()
    {
        var sync = new SyncGreetings(new Source("Ben", "Cleo"), _greetings, new SystemClock());

        await sync.ExecuteAsync(Ct);
        await sync.ExecuteAsync(Ct);

        Assert.Equal(2, (await new ListGreetings(_greetings).ExecuteAsync(Ct)).Count);
    }

    private sealed class Source(params string[] names) : IGreetingSource
    {
        public Task<IReadOnlyList<string>> FetchNamesAsync(CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<string>>(names);
    }
}
