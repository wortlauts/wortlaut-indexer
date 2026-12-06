using System.Runtime.CompilerServices;
using System.Xml;
using Wortlaut.Indexer.Model;
using Wortlaut.Indexer.Parsing;

namespace Wortlaut.Indexer.Indexing;

public sealed class ProtocolImporter(ISpeechStore store)
{
    public async IAsyncEnumerable<ProtocolImportResult> ImportAsync(
        IEnumerable<string> protocolFiles,
        int? legislativePeriod,
        [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        await store.PrepareAsync(cancellationToken);

        foreach (var file in protocolFiles)
        {
            var protocol = Parse(file);
            if (legislativePeriod is null || protocol.Header.LegislativePeriod == legislativePeriod)
            {
                yield return await ImportAsync(protocol, cancellationToken);
            }
        }
    }

    public async Task<ProtocolImportResult> ImportAsync(ParsedProtocol protocol, CancellationToken cancellationToken)
    {
        var speeches = protocol.Speeches.Select(ContentHash.Seal).ToList();
        var knownHashes = await store.GetContentHashesAsync(
            protocol.Header.LegislativePeriod, protocol.Header.Session, cancellationToken);

        var changed = speeches
            .Where(speech => !knownHashes.TryGetValue(speech.Id, out var hash) || hash != speech.ContentHash)
            .ToList();

        if (changed.Count > 0)
        {
            await store.IndexAsync(changed, cancellationToken);
        }

        var stale = SpeechIdsDroppedByRevision(speeches, knownHashes);
        if (stale.Count > 0)
        {
            await store.DeleteAsync(stale, cancellationToken);
        }

        var added = changed.Count(speech => !knownHashes.ContainsKey(speech.Id));
        return new ProtocolImportResult(protocol.Header, speeches.Count, added, changed.Count - added, stale.Count);
    }

    private static List<string> SpeechIdsDroppedByRevision(IReadOnlyCollection<Speech> speeches, IReadOnlyDictionary<string, string> knownHashes) =>
        IsLikelyBrokenFile(speeches)
            ? []
            : knownHashes.Keys.Except(speeches.Select(speech => speech.Id)).ToList();

    private static bool IsLikelyBrokenFile(IReadOnlyCollection<Speech> speeches) => speeches.Count == 0;

    private static ParsedProtocol Parse(string file)
    {
        try
        {
            return ProtocolParser.ParseFile(file);
        }
        catch (Exception exception) when (exception is ProtocolFormatException or XmlException)
        {
            throw new ProtocolFormatException($"{Path.GetFileName(file)}: {exception.Message}");
        }
    }
}
