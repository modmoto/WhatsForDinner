using WhatsForDinner.Application.Ports;

namespace WhatsForDinner.Adapters.Sync;

/// <summary>Stands in for an external system. A real one gets its own adapter project.</summary>
internal sealed class FakeGreetingSource : IGreetingSource
{
    public Task<IReadOnlyList<string>> FetchNamesAsync(CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<string>>(["Sync", "Hangfire", "MongoDB"]);
}
