using Wortlaut.Indexer.Sources;
using Wortlaut.Indexer.Sync;

namespace Wortlaut.Indexer.Tests.Sync;

public class SyncPlannerTests
{
    private static readonly IReadOnlyCollection<ProtocolListing> Listing =
    [
        Protocol(3, "2026-11-12"),
        Protocol(1, "2026-11-10"),
        Protocol(4, "2026-11-13"),
        Protocol(2, "2026-11-11"),
    ];

    [Fact]
    public void ProtocolsThatAreNotIndexedYet_AreSelected()
    {
        var selected = Select(indexed: [1, 2, 3], recheckLast: 0);

        Assert.Equal([4], Sessions(selected));
    }

    [Fact]
    public void TheNewestProtocols_AreCheckedAgainEvenWhenIndexed()
    {
        var selected = Select(indexed: [1, 2, 3, 4], recheckLast: 2);

        Assert.Equal([3, 4], Sessions(selected));
    }

    [Fact]
    public void NewAndRecentProtocols_AreSelectedOnceInSessionOrder()
    {
        var selected = Select(indexed: [3, 4], recheckLast: 1);

        Assert.Equal([1, 2, 4], Sessions(selected));
    }

    [Fact]
    public void WithoutALimit_EveryProtocolIsSelectedEvenWhenIndexed()
    {
        var selected = Select(indexed: [1, 2, 3, 4], recheckLast: null);

        Assert.Equal([1, 2, 3, 4], Sessions(selected));
    }

    [Fact]
    public void WhenEverythingIsIndexedAndNothingIsRechecked_NothingIsSelected()
    {
        Assert.Empty(Select(indexed: [1, 2, 3, 4], recheckLast: 0));
    }

    [Fact]
    public void WithADateRange_EveryProtocolInTheRangeIsSelectedEvenWhenIndexed()
    {
        var options = new SyncOptions(21, RecheckLast: 0, From: new DateOnly(2026, 11, 11), To: new DateOnly(2026, 11, 12));

        var selected = SyncPlanner.Select(Listing, new HashSet<int> { 1, 2, 3, 4 }, options);

        Assert.Equal([2, 3], Sessions(selected));
    }

    [Fact]
    public void WithAnOpenEndedRange_ProtocolsWithoutADateAreLeftOut()
    {
        var listing = new[] { Protocol(1, "2026-11-10"), new ProtocolListing(2, Date: null, new Uri("https://example.org/21002.xml")) };
        var options = new SyncOptions(21, RecheckLast: 0, From: new DateOnly(2026, 1, 1));

        var selected = SyncPlanner.Select(listing, new HashSet<int>(), options);

        Assert.Equal([1], Sessions(selected));
    }

    private static IReadOnlyList<ProtocolListing> Select(int[] indexed, int? recheckLast) =>
        SyncPlanner.Select(Listing, indexed.ToHashSet(), new SyncOptions(21, recheckLast));

    private static int[] Sessions(IEnumerable<ProtocolListing> protocols) => protocols.Select(protocol => protocol.Session).ToArray();

    private static ProtocolListing Protocol(int session, string date) =>
        new(session, DateOnly.ParseExact(date, "yyyy-MM-dd"), new Uri($"https://example.org/21{session:000}.xml"));
}
