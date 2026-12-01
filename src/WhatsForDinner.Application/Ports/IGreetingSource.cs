namespace WhatsForDinner.Application.Ports;

/// <summary>The external system the sync process reads from.</summary>
public interface IGreetingSource
{
    Task<IReadOnlyList<string>> FetchNamesAsync(CancellationToken ct = default);
}
