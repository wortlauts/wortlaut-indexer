using Wortlaut.Indexer.Parsing;

namespace Wortlaut.Indexer.Indexing;

public sealed record ProtocolImportResult(
    ProtocolHeader Header, int SpeechCount, int AddedCount, int UpdatedCount, int RemovedCount)
{
    public int WrittenCount => AddedCount + UpdatedCount;

    public string Describe() =>
        $"{Header.LegislativePeriod}/{Header.Session}: {WrittenCount} of {SpeechCount} speeches written " +
        $"({AddedCount} new, {UpdatedCount} updated), {RemovedCount} removed";
}
