using Wortlaut.Indexer.Indexing;
using Wortlaut.Indexer.Logging;

namespace Wortlaut.Indexer.Sync;

public sealed class SyncLog(IEventLog log, TimeProvider clock)
{
    public const string ProtocolAction = "sync.protocol";
    public const string RunAction = "sync.run";

    public Task WriteProtocolAsync(Guid runId, SyncOptions options, SyncStepResult step, CancellationToken cancellationToken)
    {
        var fields = Fields(runId, options);
        fields["sync.session"] = step.Protocol.Session;

        if (step.Import is not { } import)
        {
            fields["error.message"] = step.Error;
            return WriteAsync(
                new LogEvent(clock.GetUtcNow(), ProtocolAction, EventOutcome.Failure,
                    $"{options.LegislativePeriod}/{step.Protocol.Session} failed: {step.Error}", fields),
                cancellationToken);
        }

        fields["sync.speeches_total"] = import.SpeechCount;
        fields["sync.speeches_added"] = import.AddedCount;
        fields["sync.speeches_updated"] = import.UpdatedCount;
        fields["sync.speeches_removed"] = import.RemovedCount;
        return WriteAsync(
            new LogEvent(clock.GetUtcNow(), ProtocolAction, EventOutcome.Success, import.Describe(), fields),
            cancellationToken);
    }

    public Task WriteRunAsync(
        Guid runId, SyncOptions options, SyncSummary summary, TimeSpan duration, string? error, CancellationToken cancellationToken)
    {
        var fields = Fields(runId, options);
        fields["sync.protocols_checked"] = summary.ProtocolsChecked;
        fields["sync.protocols_failed"] = summary.ProtocolsFailed;
        fields["sync.speeches_added"] = summary.SpeechesAdded;
        fields["sync.speeches_updated"] = summary.SpeechesUpdated;
        fields["sync.speeches_removed"] = summary.SpeechesRemoved;
        fields["sync.duration_ms"] = (long)duration.TotalMilliseconds;
        fields["error.message"] = error;

        var outcome = summary.Succeeded && error is null ? EventOutcome.Success : EventOutcome.Failure;
        var message = error is null ? summary.ToString() : $"{summary} - aborted: {error}";
        return WriteAsync(new LogEvent(clock.GetUtcNow(), RunAction, outcome, message, fields), cancellationToken);
    }

    private static Dictionary<string, object?> Fields(Guid runId, SyncOptions options) => new()
    {
        ["sync.run_id"] = runId.ToString(),
        ["sync.legislative_period"] = options.LegislativePeriod,
    };

    // The log must never be the reason that an import fails.
    private async Task WriteAsync(LogEvent logEvent, CancellationToken cancellationToken)
    {
        try
        {
            await log.WriteAsync([logEvent], cancellationToken);
        }
        catch (Exception exception) when (exception is EsException or HttpRequestException)
        {
            await Console.Error.WriteLineAsync($"The event could not be written to the log: {exception.Message}");
        }
    }
}
