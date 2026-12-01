using WhatsForDinner.Application.Ports;
using WhatsForDinner.Domain.Greetings;

namespace WhatsForDinner.Application.UseCases;

public sealed class SayHello(IGreetingRepository greetings, IClock clock)
{
    public async Task<Greeting> ExecuteAsync(string? name, CancellationToken ct = default)
    {
        var greeting = Greeting.Create(name, GreetingSource.App, clock.Now);
        await greetings.AddAsync(greeting, ct);
        return greeting;
    }
}

public sealed class ListGreetings(IGreetingRepository greetings)
{
    public const int Count = 10;

    public Task<IReadOnlyList<Greeting>> ExecuteAsync(CancellationToken ct = default) => greetings.LatestAsync(Count, ct);
}
