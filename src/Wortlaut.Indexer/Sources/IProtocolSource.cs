namespace Wortlaut.Indexer.Sources;

public interface IProtocolSource
{
    IAsyncEnumerable<ProtocolListing> ListAsync(int legislativePeriod, CancellationToken cancellationToken);

    Task<Stream> OpenAsync(ProtocolListing protocol, CancellationToken cancellationToken);
}
