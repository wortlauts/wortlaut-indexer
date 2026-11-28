using Wortlaut.Indexer.Indexing;
using Wortlaut.Indexer.Sources;

namespace Wortlaut.Indexer.Sync;

public sealed record SyncStepResult(ProtocolListing Protocol, ProtocolImportResult? Import, string? Error)
{
    public bool Failed => Error is not null;
}
