namespace Wortlaut.Indexer.Logging;

public enum EventOutcome
{
    Success,
    Failure,
}

public sealed record LogEvent(
    DateTimeOffset Timestamp,
    string Action,
    EventOutcome Outcome,
    string Message,
    IReadOnlyDictionary<string, object?> Fields);
