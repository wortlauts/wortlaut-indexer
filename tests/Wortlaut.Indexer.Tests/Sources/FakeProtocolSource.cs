using System.Text;
using Wortlaut.Indexer.Sources;

namespace Wortlaut.Indexer.Tests.Sources;

internal sealed class FakeProtocolSource : IProtocolSource
{
    private readonly Dictionary<ProtocolListing, string> contents = [];
    private readonly HashSet<int> unavailableSessions = [];

    public List<int> OpenedSessions { get; } = [];

    public ProtocolListing Add(int session, string date, string xml, int legislativePeriod = 21)
    {
        var protocol = new ProtocolListing(
            session,
            DateOnly.ParseExact(date, "yyyy-MM-dd"),
            new Uri($"https://www.bundestag.de/resource/blob/{session}/{legislativePeriod}{session:000}.xml"));
        contents[protocol] = xml;
        return protocol;
    }

    public void MakeUnavailable(int session) => unavailableSessions.Add(session);

    public IAsyncEnumerable<ProtocolListing> ListAsync(int legislativePeriod, CancellationToken cancellationToken) =>
        contents.Keys.ToAsyncEnumerable();

    public Task<Stream> OpenAsync(ProtocolListing protocol, CancellationToken cancellationToken)
    {
        OpenedSessions.Add(protocol.Session);
        return unavailableSessions.Contains(protocol.Session)
            ? throw new HttpRequestException("503 Service Unavailable")
            : Task.FromResult<Stream>(new MemoryStream(Encoding.UTF8.GetBytes(contents[protocol])));
    }
}
