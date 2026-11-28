using Wortlaut.Indexer.Sources;

namespace Wortlaut.Indexer.Sync;

internal static class SyncPlanner
{
    public static IReadOnlyList<ProtocolListing> Select(
        IReadOnlyCollection<ProtocolListing> listing, IReadOnlySet<int> indexedSessions, SyncOptions options)
    {
        var selected = options switch
        {
            { HasDateRange: true } => listing.Where(protocol => options.IncludesDate(protocol.Date)),
            { RecheckLast: { } recheckLast } => NewOrRecent(listing, indexedSessions, recheckLast),
            _ => listing,
        };

        return selected.OrderBy(protocol => protocol.Session).ToList();
    }

    private static IEnumerable<ProtocolListing> NewOrRecent(
        IReadOnlyCollection<ProtocolListing> listing, IReadOnlySet<int> indexedSessions, int recheckLast)
    {
        var recentSessions = listing
            .OrderByDescending(protocol => protocol.Session)
            .Take(recheckLast)
            .Select(protocol => protocol.Session)
            .ToHashSet();

        return listing.Where(protocol => !indexedSessions.Contains(protocol.Session) || recentSessions.Contains(protocol.Session));
    }
}
