namespace Wortlaut.Indexer.Logging;

public interface IEventLog
{
    Task WriteAsync(IReadOnlyCollection<LogEvent> events, CancellationToken cancellationToken);
}
