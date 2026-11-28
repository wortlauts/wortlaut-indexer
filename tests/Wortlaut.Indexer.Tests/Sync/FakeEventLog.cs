using Wortlaut.Indexer.Logging;

namespace Wortlaut.Indexer.Tests.Sync;

internal sealed class FakeEventLog : IEventLog
{
    public List<LogEvent> Events { get; } = [];

    public Exception? Failure { get; set; }

    public Task WriteAsync(IReadOnlyCollection<LogEvent> events, CancellationToken cancellationToken)
    {
        if (Failure is not null)
        {
            throw Failure;
        }

        Events.AddRange(events);
        return Task.CompletedTask;
    }
}
