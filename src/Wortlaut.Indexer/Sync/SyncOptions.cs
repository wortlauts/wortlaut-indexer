namespace Wortlaut.Indexer.Sync;

public sealed record SyncOptions(int LegislativePeriod, int? RecheckLast = null, DateOnly? From = null, DateOnly? To = null)
{
    public bool HasDateRange => From is not null || To is not null;

    public bool IncludesDate(DateOnly? date) =>
        date is not null && (From is null || date >= From) && (To is null || date <= To);
}
