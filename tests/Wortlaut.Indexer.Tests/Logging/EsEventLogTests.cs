using System.Text;
using System.Text.Json;
using Wortlaut.Indexer.Indexing;
using Wortlaut.Indexer.Logging;
using Wortlaut.Indexer.Tests.Indexing;

namespace Wortlaut.Indexer.Tests.Logging;

[Trait("Category", "Integration")]
public class EsEventLogTests : IClassFixture<EsFixture>, IDisposable
{
    private readonly CancellationToken cancellationToken = TestContext.Current.CancellationToken;
    private readonly HttpClient http;
    private readonly string dataStream = $"wortlaut-logs-test-{Guid.NewGuid():N}"[..28];

    public EsEventLogTests(EsFixture elasticsearch) => http = elasticsearch.CreateClient();

    public void Dispose() => http.Dispose();

    [Fact]
    public async Task Event_IsWrittenToTheDataStreamWithItsFields()
    {
        await CreateDataStreamTemplate();
        var logEvent = new LogEvent(
            new DateTimeOffset(2026, 11, 28, 6, 30, 0, TimeSpan.Zero),
            "sync.run",
            EventOutcome.Failure,
            "Done: 3 protocols checked",
            new Dictionary<string, object?> { ["sync.protocols_checked"] = 3, ["error.message"] = "boom", ["sync.unused"] = null });

        await new EsEventLog(http, "indexer", dataStream).WriteAsync([logEvent], cancellationToken);
        var stored = await Search();

        Assert.Equal("2026-11-28T06:30:00.0000000+00:00", stored.GetProperty("@timestamp").GetString());
        Assert.Equal("indexer", stored.GetProperty("service.name").GetString());
        Assert.Equal("error", stored.GetProperty("log.level").GetString());
        Assert.Equal("failure", stored.GetProperty("event.outcome").GetString());
        Assert.Equal("sync.run", stored.GetProperty("event.action").GetString());
        Assert.Equal(3, stored.GetProperty("sync.protocols_checked").GetInt32());
        Assert.False(stored.TryGetProperty("sync.unused", out _));
    }

    [Fact]
    public async Task ARejectedWrite_IsReportedAsAnError()
    {
        var logEvent = new LogEvent(DateTimeOffset.UtcNow, "sync.run", EventOutcome.Success, "ok", new Dictionary<string, object?>());
        using var forbidden = new HttpClient(new StatusHandler(System.Net.HttpStatusCode.Forbidden)) { BaseAddress = new Uri("http://localhost") };

        await Assert.ThrowsAsync<EsException>(() =>
            new EsEventLog(forbidden, "indexer", dataStream).WriteAsync([logEvent], cancellationToken));
    }

    [Fact]
    public async Task WithoutEvents_NothingIsSent()
    {
        using var forbidden = new HttpClient(new StatusHandler(System.Net.HttpStatusCode.Forbidden)) { BaseAddress = new Uri("http://localhost") };

        await new EsEventLog(forbidden, "indexer", dataStream).WriteAsync([], cancellationToken);
    }

    private async Task CreateDataStreamTemplate()
    {
        var template = """{"index_patterns":["STREAM"],"data_stream":{},"priority":500,"template":{"mappings":{"properties":{"@timestamp":{"type":"date"}}}}}""".Replace("STREAM", dataStream);
        using var content = new StringContent(template, Encoding.UTF8, "application/json");
        using var response = await http.PutAsync($"_index_template/{dataStream}", content, cancellationToken);
        response.EnsureSuccessStatusCode();
    }

    private async Task<JsonElement> Search()
    {
        using var refresh = await http.PostAsync($"{dataStream}/_refresh", content: null, cancellationToken);
        using var response = await http.GetAsync($"{dataStream}/_search", cancellationToken);
        var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync(cancellationToken));
        return document.RootElement.GetProperty("hits").GetProperty("hits")[0].GetProperty("_source").Clone();
    }

    private sealed class StatusHandler(System.Net.HttpStatusCode status) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(new HttpResponseMessage(status) { Content = new StringContent("{\"error\":\"denied\"}") });
    }
}
