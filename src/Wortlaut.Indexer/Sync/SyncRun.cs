namespace Wortlaut.Indexer.Sync;

public sealed class SyncRun(ProtocolSync sync, SyncLog log, TimeProvider clock)
{
    public async Task<SyncSummary> RunAsync(SyncOptions options, Action<SyncStepResult> onStep, CancellationToken cancellationToken)
    {
        var runId = Guid.NewGuid();
        var started = clock.GetTimestamp();
        var summary = new SyncSummary();

        try
        {
            await foreach (var step in sync.RunAsync(options, cancellationToken))
            {
                summary.Add(step);
                onStep(step);
                await log.WriteProtocolAsync(runId, options, step, cancellationToken);
            }
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            await log.WriteRunAsync(runId, options, summary, clock.GetElapsedTime(started), exception.Message, cancellationToken);
            throw;
        }

        await log.WriteRunAsync(runId, options, summary, clock.GetElapsedTime(started), error: null, cancellationToken);
        return summary;
    }
}
