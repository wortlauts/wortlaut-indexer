namespace Wortlaut.Indexer.Sources;

public sealed record ProtocolListing(int Session, DateOnly? Date, Uri Url)
{
    public string FileName => Url.Segments[^1];
}
