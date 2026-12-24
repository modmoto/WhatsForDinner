using Hangfire.Console;
using Hangfire.Console.Progress;
using Hangfire.Server;
using WhatsForDinner.Application.Ports;

namespace WhatsForDinner.Adapters.Sync;

/// <summary>
/// Copies our own log lines and the progress into the console of the running job, which the Hangfire dashboard shows.
/// </summary>
public sealed class JobConsole : IServerFilter, ILoggerProvider, ILogger, IJobProgress
{
    private static readonly TimeSpan TextEvery = TimeSpan.FromSeconds(30);
    private readonly AsyncLocal<PerformContext?> _job = new();

    public void OnPerforming(PerformingContext context) => _job.Value = context;

    public void OnPerformed(PerformedContext context) => _job.Value = null;

    public void Report(string what, int done, int total)
    {
        if (_job.Value is not { } job || total <= 0) return;
        var key = $"progress:{what}";
        if (!job.Items.TryGetValue(key, out var item))
            job.Items[key] = item = new Progress(job.WriteProgressBar(what), done, DateTimeOffset.UtcNow);
        var progress = (Progress)item!;
        progress.Bar.SetValue(100.0 * done / total);

        var now = DateTimeOffset.UtcNow;
        if (done < total && now - progress.WrittenAt < TextEvery) return;
        progress.WrittenAt = now;
        var steps = done - progress.DoneAtStart;
        var left = steps > 0 && done < total ? $", about {Text((now - progress.Start) / steps * (total - done))} left" : "";
        job.WriteLine($"{what}: {done} of {total}{left}");
    }

    private static string Text(TimeSpan time) => time.TotalHours >= 1
        ? $"{(int)time.TotalHours} h {time.Minutes} min"
        : $"{Math.Max(1, (int)Math.Ceiling(time.TotalMinutes))} min";

    private sealed class Progress(IProgressBar bar, int doneAtStart, DateTimeOffset start)
    {
        public IProgressBar Bar { get; } = bar;
        public int DoneAtStart { get; } = doneAtStart;
        public DateTimeOffset Start { get; } = start;
        public DateTimeOffset WrittenAt { get; set; } = start;
    }

    public ILogger CreateLogger(string category) =>
        category.StartsWith("WhatsForDinner.", StringComparison.Ordinal)
            ? this
            : Microsoft.Extensions.Logging.Abstractions.NullLogger.Instance;

    public bool IsEnabled(LogLevel level) => level >= LogLevel.Information && _job.Value is not null;

    public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

    public void Log<TState>(LogLevel level, EventId id, TState state, Exception? exception,
        Func<TState, Exception?, string> formatter)
    {
        if (!IsEnabled(level)) return;
        var color = level switch
        {
            >= LogLevel.Error => ConsoleTextColor.Red,
            LogLevel.Warning => ConsoleTextColor.Yellow,
            _ => null,
        };
        var cause = exception is null ? "" : $" – {exception.GetType().Name}: {exception.Message}";
        var line = formatter(state, exception) + cause;
        if (color is null) _job.Value!.WriteLine(line);
        else _job.Value!.WriteLine(color, line);
    }

    public void Dispose() { }
}
