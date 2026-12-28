using WhatsForDinner.Application.Ports;
using WhatsForDinner.Domain.Households;

namespace WhatsForDinner.Adapters.Tests;

/// <summary>Of one user; StartedAt set to the past ends the trial.</summary>
internal sealed class Trials : ITrialRepository
{
    public DateTimeOffset? StartedAt { get; set; }

    public Task<Trial> StartOrFindAsync(string userId, DateTimeOffset now, CancellationToken ct = default) =>
        Task.FromResult(new Trial(userId, StartedAt ??= now));

    public Task<Trial?> FindAsync(string userId, CancellationToken ct = default) =>
        Task.FromResult(StartedAt is { } at ? new Trial(userId, at) : null);

    public Task ApproveAsync(string userId, CancellationToken ct = default) => Task.CompletedTask;
}
