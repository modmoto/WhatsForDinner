using WhatsForDinner.Domain.Greetings;

namespace WhatsForDinner.Application.Ports;

public interface IGreetingRepository
{
    Task AddAsync(Greeting greeting, CancellationToken ct = default);

    /// <summary>Newest first.</summary>
    Task<IReadOnlyList<Greeting>> LatestAsync(int count, CancellationToken ct = default);

    Task<bool> ExistsAsync(string name, GreetingSource source, CancellationToken ct = default);
}
