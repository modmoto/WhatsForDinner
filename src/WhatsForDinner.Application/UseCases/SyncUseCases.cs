using WhatsForDinner.Application.Ports;
using WhatsForDinner.Domain.Greetings;

namespace WhatsForDinner.Application.UseCases;

public sealed class RequestGreetingSync(ISyncQueue queue)
{
    public void Execute() => queue.RequestGreetingSync();
}

/// <summary>Runs in the sync process. Running it again adds nothing twice.</summary>
public sealed class SyncGreetings(IGreetingSource source, IGreetingRepository greetings, IClock clock)
{
    public async Task ExecuteAsync(CancellationToken ct = default)
    {
        foreach (var name in await source.FetchNamesAsync(ct))
        {
            var greeting = Greeting.Create(name, GreetingSource.Sync, clock.Now);
            if (!await greetings.ExistsAsync(greeting.Name, greeting.Source, ct))
                await greetings.AddAsync(greeting, ct);
        }
    }
}
