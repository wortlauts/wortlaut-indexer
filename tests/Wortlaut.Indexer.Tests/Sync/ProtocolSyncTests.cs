using Wortlaut.Indexer.Indexing;
using Wortlaut.Indexer.Sync;
using Wortlaut.Indexer.Tests.Indexing;
using Wortlaut.Indexer.Tests.Sources;

namespace Wortlaut.Indexer.Tests.Sync;

public class ProtocolSyncTests
{
    private readonly CancellationToken cancellationToken = TestContext.Current.CancellationToken;
    private readonly FakeProtocolSource source = new();
    private readonly InMemorySpeechStore store = new();

    [Fact]
    public async Task ProtocolsThatAreNotIndexedYet_AreImportedWithoutKeepingFiles()
    {
        AddProtocol(1, "2026-11-10", (100, "Erste Rede."));
        AddProtocol(2, "2026-11-11", (100, "Zweite Rede."), (200, "Dritte Rede."));

        var steps = await Sync(recheckLast: 0);

        Assert.Equal([1, 2], steps.Select(step => step.Protocol.Session));
        Assert.Equal(3, store.Speeches.Count);
        Assert.Equal(1, store.PrepareCalls);
    }

    [Fact]
    public async Task IndexedProtocolsOutsideTheRecheckWindow_AreNotFetched()
    {
        AddProtocol(1, "2026-11-10", (100, "Erste Rede."));
        AddProtocol(2, "2026-11-11", (100, "Zweite Rede."));
        await Sync(recheckLast: 0);
        source.OpenedSessions.Clear();

        var steps = await Sync(recheckLast: 0);

        Assert.Empty(steps);
        Assert.Empty(source.OpenedSessions);
    }

    [Fact]
    public async Task ACorrectedRecentProtocol_IsWrittenAgain()
    {
        AddProtocol(1, "2026-11-10", (100, "Erste Rede."));
        await Sync(recheckLast: 1);
        AddProtocol(1, "2026-11-10", (100, "Korrigierte Rede."));

        var steps = await Sync(recheckLast: 1);

        Assert.Equal(1, Assert.Single(steps).Import!.WrittenCount);
        Assert.Equal("Korrigierte Rede.", Assert.Single(store.Speeches.Values).Text);
    }

    [Fact]
    public async Task AnUnchangedRecentProtocol_WritesNothing()
    {
        AddProtocol(1, "2026-11-10", (100, "Erste Rede."));
        await Sync(recheckLast: 1);

        var steps = await Sync(recheckLast: 1);

        Assert.Equal(0, Assert.Single(steps).Import!.WrittenCount);
    }

    [Fact]
    public async Task ASpeechThatDisappearedFromACorrectedProtocol_IsRemoved()
    {
        AddProtocol(1, "2026-11-10", (100, "Erste Rede."), (200, "Zweite Rede."));
        await Sync(recheckLast: 1);
        AddProtocol(1, "2026-11-10", (100, "Erste Rede."));

        var steps = await Sync(recheckLast: 1);

        Assert.Equal(1, Assert.Single(steps).Import!.RemovedCount);
        Assert.Equal(["21-1-00100"], store.Speeches.Keys);
    }

    [Fact]
    public async Task AFailingProtocol_DoesNotStopTheOthers()
    {
        AddProtocol(1, "2026-11-10", (100, "Erste Rede."));
        AddProtocol(2, "2026-11-11", (100, "Zweite Rede."));
        AddProtocol(3, "2026-11-12", (100, "Dritte Rede."));
        source.MakeUnavailable(2);

        var steps = await Sync(recheckLast: 0);

        Assert.Equal([false, true, false], steps.Select(step => step.Failed));
        Assert.Contains("503", steps[1].Error);
        Assert.Equal(["21-1-00100", "21-3-00100"], store.Speeches.Keys.Order());
    }

    [Fact]
    public async Task AMalformedProtocol_IsReportedAsFailed()
    {
        source.Add(1, "2026-11-10", "<dbtplenarprotokoll wahlperiode=\"21\"");

        var step = Assert.Single(await Sync(recheckLast: 0));

        Assert.True(step.Failed);
        Assert.Empty(store.Speeches);
    }

    [Fact]
    public async Task AProtocolThatContainsAnotherSession_IsRejectedAndLeavesTheIndexUntouched()
    {
        source.Add(2, "2026-11-11", ProtocolXml.Create(21, 1, "2026-11-10", (100, "Rede aus Sitzung 1.")));

        var step = Assert.Single(await Sync(recheckLast: 0));

        Assert.Contains("listed as 21/2 but contains 21/1", step.Error);
        Assert.Empty(store.Speeches);
    }

    [Fact]
    public async Task WithADateRange_OnlyProtocolsInTheRangeAreChecked()
    {
        AddProtocol(1, "2026-11-10", (100, "Erste Rede."));
        AddProtocol(2, "2026-11-11", (100, "Zweite Rede."));
        AddProtocol(3, "2026-11-12", (100, "Dritte Rede."));

        var steps = await Sync(new SyncOptions(21, RecheckLast: 0, From: new DateOnly(2026, 11, 11), To: new DateOnly(2026, 11, 11)));

        Assert.Equal([2], steps.Select(step => step.Protocol.Session));
    }

    private void AddProtocol(int session, string date, params (int Number, string Text)[] speeches) =>
        source.Add(session, date, ProtocolXml.Create(21, session, date, speeches));

    private Task<List<SyncStepResult>> Sync(int recheckLast) => Sync(new SyncOptions(21, recheckLast));

    private async Task<List<SyncStepResult>> Sync(SyncOptions options) =>
        await new ProtocolSync(source, store, new ProtocolImporter(store)).RunAsync(options, cancellationToken).ToListAsync(cancellationToken);
}
