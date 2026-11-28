using Wortlaut.Indexer.Indexing;
using Wortlaut.Indexer.Logging;
using Wortlaut.Indexer.Sync;
using Wortlaut.Indexer.Tests.Indexing;
using Wortlaut.Indexer.Tests.Sources;

namespace Wortlaut.Indexer.Tests.Sync;

public class SyncRunTests
{
    private readonly CancellationToken cancellationToken = TestContext.Current.CancellationToken;
    private readonly FakeProtocolSource source = new();
    private readonly InMemorySpeechStore store = new();
    private readonly FakeEventLog eventLog = new();
    private readonly SyncOptions options = new(21, RecheckLast: 0);

    [Fact]
    public async Task EveryProtocol_IsLoggedWithItsSpeechCounts()
    {
        AddProtocol(1, (100, "Erste Rede."), (200, "Zweite Rede."));

        await Run();

        var logged = Assert.Single(eventLog.Events, logEvent => logEvent.Action == SyncLog.ProtocolAction);
        Assert.Equal(EventOutcome.Success, logged.Outcome);
        Assert.Equal(21, logged.Fields["sync.legislative_period"]);
        Assert.Equal(1, logged.Fields["sync.session"]);
        Assert.Equal(
            new object?[] { 2, 2, 0, 0 },
            [logged.Fields["sync.speeches_total"], logged.Fields["sync.speeches_added"], logged.Fields["sync.speeches_updated"], logged.Fields["sync.speeches_removed"]]);
    }

    [Fact]
    public async Task AFailedProtocol_IsLoggedAsFailureWithItsError()
    {
        AddProtocol(1, (100, "Erste Rede."));
        source.MakeUnavailable(1);

        await Run();

        var logged = Assert.Single(eventLog.Events, logEvent => logEvent.Action == SyncLog.ProtocolAction);
        Assert.Equal(EventOutcome.Failure, logged.Outcome);
        Assert.Contains("503", (string?)logged.Fields["error.message"]);
    }

    [Fact]
    public async Task TheRun_IsLoggedOnceWithTotalsAndTheSameRunIdAsItsProtocols()
    {
        AddProtocol(1, (100, "Erste Rede."));
        AddProtocol(2, (100, "Zweite Rede."), (200, "Dritte Rede."));

        await Run();

        var run = Assert.Single(eventLog.Events, logEvent => logEvent.Action == SyncLog.RunAction);
        Assert.Equal(EventOutcome.Success, run.Outcome);
        Assert.Equal(
            new object?[] { 2, 0, 3 },
            [run.Fields["sync.protocols_checked"], run.Fields["sync.protocols_failed"], run.Fields["sync.speeches_added"]]);
        Assert.True((long)run.Fields["sync.duration_ms"]! >= 0);
        Assert.All(eventLog.Events, logEvent => Assert.Equal(run.Fields["sync.run_id"], logEvent.Fields["sync.run_id"]));
    }

    [Fact]
    public async Task ARunWithAFailedProtocol_IsLoggedAsFailure()
    {
        AddProtocol(1, (100, "Erste Rede."));
        source.MakeUnavailable(1);

        var summary = await Run();

        var run = Assert.Single(eventLog.Events, logEvent => logEvent.Action == SyncLog.RunAction);
        Assert.Equal(EventOutcome.Failure, run.Outcome);
        Assert.Equal(1, run.Fields["sync.protocols_failed"]);
        Assert.False(summary.Succeeded);
    }

    [Fact]
    public async Task ARunThatBreaksOff_IsLoggedAsFailureAndTheErrorIsRethrown()
    {
        AddProtocol(1, (100, "Erste Rede."));
        store.FailOnPrepare = new EsException("Elasticsearch is down");

        await Assert.ThrowsAsync<EsException>(Run);

        var run = Assert.Single(eventLog.Events);
        Assert.Equal(SyncLog.RunAction, run.Action);
        Assert.Equal(EventOutcome.Failure, run.Outcome);
        Assert.Equal("Elasticsearch is down", run.Fields["error.message"]);
    }

    [Fact]
    public async Task ALogThatCannotBeWritten_DoesNotFailTheRun()
    {
        AddProtocol(1, (100, "Erste Rede."));
        eventLog.Failure = new EsException("log is read-only");

        var summary = await Run();

        Assert.True(summary.Succeeded);
        Assert.Single(store.Speeches);
    }

    [Fact]
    public async Task EveryStep_IsReportedToTheCaller()
    {
        AddProtocol(1, (100, "Erste Rede."));
        AddProtocol(2, (100, "Zweite Rede."));
        var reported = new List<int>();

        await new SyncRun(NewSync(), NewSyncLog(), TimeProvider.System)
            .RunAsync(options, step => reported.Add(step.Protocol.Session), cancellationToken);

        Assert.Equal([1, 2], reported);
    }

    private Task<SyncSummary> Run() =>
        new SyncRun(NewSync(), NewSyncLog(), TimeProvider.System).RunAsync(options, _ => { }, cancellationToken);

    private ProtocolSync NewSync() => new(source, store, new ProtocolImporter(store));

    private SyncLog NewSyncLog() => new(eventLog, TimeProvider.System);

    private void AddProtocol(int session, params (int Number, string Text)[] speeches) =>
        source.Add(session, "2026-11-10", ProtocolXml.Create(21, session, "2026-11-10", speeches));
}
