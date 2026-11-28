using System.Net;
using Wortlaut.Indexer.Sources;

namespace Wortlaut.Indexer.Tests.Sources;

public class BundestagProtocolSourceTests
{
    private const string FirstProtocolUrl = "https://www.bundestag.de/resource/blob/1/21001.xml";
    private const string SecondProtocolUrl = "https://www.bundestag.de/resource/blob/2/21002.xml";

    private readonly CancellationToken cancellationToken = TestContext.Current.CancellationToken;
    private readonly StubHandler handler = new();

    [Fact]
    public async Task AllListingPages_AreReadUntilAnEmptyPageAppears()
    {
        var protocols = await Source().ListAsync(21, cancellationToken).ToListAsync(cancellationToken);

        Assert.Equal([FirstProtocolUrl, SecondProtocolUrl], protocols.Select(protocol => protocol.Url.ToString()));
        Assert.Equal([1, 2], protocols.Select(protocol => protocol.Session));
        Assert.Equal(
            [
                "https://www.bundestag.de/ajax/filterlist/de/services/opendata/1058442-1058442?offset=0",
                "https://www.bundestag.de/ajax/filterlist/de/services/opendata/1058442-1058442?offset=10",
            ],
            handler.RequestedUrls);
    }

    [Fact]
    public async Task AListingThatMatchesTheAnnouncedCount_IsAccepted()
    {
        handler.AnnouncedCount = 2;

        var protocols = await Source().ListAsync(21, cancellationToken).ToListAsync(cancellationToken);

        Assert.Equal(2, protocols.Count);
    }

    [Fact]
    public async Task AListingThatHasFewerProtocolsThanAnnounced_IsAnError()
    {
        handler.AnnouncedCount = 3;

        var exception = await Assert.ThrowsAsync<ProtocolSourceException>(async () =>
            await Source().ListAsync(21, cancellationToken).ToListAsync(cancellationToken));

        Assert.Contains("announced 3 protocols but the list contained 2", exception.Message);
    }

    [Fact]
    public async Task AListingWithoutAnyProtocol_IsAnError()
    {
        handler.EmptyListing = true;

        var exception = await Assert.ThrowsAsync<ProtocolSourceException>(async () =>
            await Source().ListAsync(21, cancellationToken).ToListAsync(cancellationToken));

        Assert.Contains("returned no protocols", exception.Message);
    }

    [Fact]
    public async Task AnErrorResponseOfTheListing_IsAnError()
    {
        handler.Status = HttpStatusCode.TooManyRequests;

        await Assert.ThrowsAsync<HttpRequestException>(async () =>
            await Source().ListAsync(21, cancellationToken).ToListAsync(cancellationToken));
    }

    [Fact]
    public async Task UnsupportedPeriod_IsRejected()
    {
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(async () =>
            await Source().ListAsync(5, cancellationToken).ToListAsync(cancellationToken));
    }

    [Fact]
    public async Task OpenedProtocol_ContainsTheDownloadedXml()
    {
        var protocol = new ProtocolListing(1, Date: null, new Uri(FirstProtocolUrl));

        await using var xml = await Source().OpenAsync(protocol, cancellationToken);

        Assert.Equal("<protocol 21001/>", await new StreamReader(xml).ReadToEndAsync(cancellationToken));
    }

    private BundestagProtocolSource Source() => new(new HttpClient(handler), pauseBetweenDownloads: TimeSpan.Zero);

    private sealed class StubHandler : HttpMessageHandler
    {
        public List<string> RequestedUrls { get; } = [];

        public int? AnnouncedCount { get; set; }

        public bool EmptyListing { get; set; }

        public HttpStatusCode Status { get; set; } = HttpStatusCode.OK;

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var url = request.RequestUri!.ToString();
            RequestedUrls.Add(url);
            var response = new HttpResponseMessage(Status) { Content = new StringContent(ContentOf(url)) };
            if (AnnouncedCount is { } count)
            {
                response.Headers.Add("hits-count", count.ToString());
            }

            return Task.FromResult(response);
        }

        private string ContentOf(string url) => url switch
        {
            _ when EmptyListing && url.Contains("offset=") => "<p>Please prove that you are human</p>",
            _ when url.EndsWith("offset=0") => $"""<a href="{FirstProtocolUrl}">XML</a><a href="{SecondProtocolUrl}">XML</a>""",
            _ when url.Contains("offset=") => "<p>no more protocols</p>",
            _ => $"<protocol {Path.GetFileNameWithoutExtension(url)}/>",
        };
    }
}
