using System.Runtime.CompilerServices;
using System.Xml;
using Wortlaut.Indexer.Indexing;
using Wortlaut.Indexer.Parsing;
using Wortlaut.Indexer.Sources;

namespace Wortlaut.Indexer.Sync;

public sealed class ProtocolSync(IProtocolSource source, ISpeechStore store, ProtocolImporter importer)
{
    public async IAsyncEnumerable<SyncStepResult> RunAsync(
        SyncOptions options, [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        await store.PrepareAsync(cancellationToken);

        var listing = await source.ListAsync(options.LegislativePeriod, cancellationToken).ToListAsync(cancellationToken);
        var indexedSessions = await store.GetIndexedSessionsAsync(options.LegislativePeriod, cancellationToken);

        foreach (var protocol in SyncPlanner.Select(listing, indexedSessions, options))
        {
            yield return await SyncProtocolAsync(protocol, options.LegislativePeriod, cancellationToken);
        }
    }

    private async Task<SyncStepResult> SyncProtocolAsync(
        ProtocolListing protocol, int legislativePeriod, CancellationToken cancellationToken)
    {
        try
        {
            await using var xml = await source.OpenAsync(protocol, cancellationToken);
            var parsed = ProtocolParser.Parse(xml);
            EnsureIsTheListedProtocol(parsed.Header, legislativePeriod, protocol);
            return new SyncStepResult(protocol, await importer.ImportAsync(parsed, cancellationToken), Error: null);
        }
        catch (Exception exception) when (IsFailureOfThisProtocol(exception, cancellationToken))
        {
            return new SyncStepResult(protocol, Import: null, exception.Message);
        }
    }

    private static void EnsureIsTheListedProtocol(ProtocolHeader header, int legislativePeriod, ProtocolListing protocol)
    {
        if (header.LegislativePeriod != legislativePeriod || header.Session != protocol.Session)
        {
            throw new ProtocolFormatException(
                $"{protocol.FileName} is listed as {legislativePeriod}/{protocol.Session} but contains {header.LegislativePeriod}/{header.Session}.");
        }
    }

    private static bool IsFailureOfThisProtocol(Exception exception, CancellationToken cancellationToken) =>
        exception is ProtocolFormatException or XmlException or HttpRequestException
        || (exception is OperationCanceledException && !cancellationToken.IsCancellationRequested);
}
