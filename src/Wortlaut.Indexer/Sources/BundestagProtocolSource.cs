using System.Runtime.CompilerServices;

namespace Wortlaut.Indexer.Sources;

public sealed class BundestagProtocolSource(HttpClient http, TimeSpan pauseBetweenDownloads) : IProtocolSource
{
    private const int ListingPageSize = 10;
    private const string HitsCountHeader = "hits-count";

    private static readonly IReadOnlyDictionary<int, string> ListingIdsByPeriod = new Dictionary<int, string>
    {
        [19] = "543410-543410",
        [20] = "866354-866354",
        [21] = "1058442-1058442",
    };

    public static IEnumerable<int> SupportedPeriods => ListingIdsByPeriod.Keys;

    public async IAsyncEnumerable<ProtocolListing> ListAsync(
        int legislativePeriod, [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        var listingId = ListingIdsByPeriod.TryGetValue(legislativePeriod, out var id)
            ? id
            : throw new ArgumentOutOfRangeException(
                nameof(legislativePeriod), $"Only the legislative periods {string.Join(", ", SupportedPeriods)} are supported.");

        var listedFiles = new HashSet<string>();
        int? announcedCount = null;

        for (var offset = 0; ; offset += ListingPageSize)
        {
            using var response = await http.GetAsync(
                $"https://www.bundestag.de/ajax/filterlist/de/services/opendata/{listingId}?offset={offset}", cancellationToken);
            response.EnsureSuccessStatusCode();
            announcedCount ??= AnnouncedCount(response);

            var protocols = ProtocolListingParser.Protocols(await response.Content.ReadAsStringAsync(cancellationToken));
            if (protocols.Count == 0)
            {
                break;
            }

            foreach (var protocol in protocols.Where(protocol => listedFiles.Add(protocol.FileName)))
            {
                yield return protocol;
            }
        }

        EnsureListingIsComplete(listedFiles.Count, announcedCount);
    }

    public async Task<Stream> OpenAsync(ProtocolListing protocol, CancellationToken cancellationToken)
    {
        await Task.Delay(pauseBetweenDownloads, cancellationToken);
        return new MemoryStream(await http.GetByteArrayAsync(protocol.Url, cancellationToken));
    }

    private static int? AnnouncedCount(HttpResponseMessage response) =>
        response.Headers.TryGetValues(HitsCountHeader, out var values) && int.TryParse(values.First(), out var count) ? count : null;

    // A blocked request or a changed page must not look like "nothing new", so an incomplete list is an error.
    private static void EnsureListingIsComplete(int listedCount, int? announcedCount)
    {
        if (listedCount == 0)
        {
            throw new ProtocolSourceException(
                "The Bundestag returned no protocols. It may block requests or have changed its page.");
        }

        if (announcedCount is { } announced && announced != listedCount)
        {
            throw new ProtocolSourceException(
                $"The Bundestag announced {announced} protocols but the list contained {listedCount}.");
        }
    }
}
