using System.Net;
using System.Text;
using System.Text.Json;
using Wortlaut.Indexer.Model;

namespace Wortlaut.Indexer.Indexing;

public sealed class EsSpeechStore(HttpClient http, IndexNames names) : ISpeechStore
{
    private const string TemplateName = "wortlaut-speeches";
    private const int BulkBatchSize = 100;
    private const int MaxSpeechesPerSession = 10_000;
    private const int MaxSessionsPerPeriod = 1_000;

    public async Task PrepareAsync(CancellationToken cancellationToken)
    {
        await EsRequest.SendAsync(http, HttpMethod.Put, $"_index_template/{TemplateName}", IndexTemplate.Json, EsRequest.JsonContentType, cancellationToken);

        if (!await IndexExistsAsync(cancellationToken))
        {
            await EsRequest.SendAsync(http, HttpMethod.Put, names.Index, body: null, EsRequest.JsonContentType, cancellationToken);
        }

        await EsRequest.SendAsync(http, HttpMethod.Put, $"{names.Index}/_alias/{names.Alias}", body: null, EsRequest.JsonContentType, cancellationToken);
    }

    public async Task<IReadOnlyDictionary<string, string>> GetContentHashesAsync(
        int legislativePeriod, int session, CancellationToken cancellationToken)
    {
        var query = new
        {
            size = MaxSpeechesPerSession,
            _source = new[] { "content_hash" },
            query = new
            {
                @bool = new
                {
                    filter = new object[]
                    {
                        new { term = new Dictionary<string, int> { ["legislative_period"] = legislativePeriod } },
                        new { term = new Dictionary<string, int> { ["session"] = session } },
                    },
                },
            },
        };

        var response = await EsRequest.SendAsync(
            http, HttpMethod.Post, $"{names.Index}/_search", JsonSerializer.Serialize(query), EsRequest.JsonContentType, cancellationToken);

        using var document = JsonDocument.Parse(response);
        return document.RootElement.GetProperty("hits").GetProperty("hits").EnumerateArray()
            .ToDictionary(
                hit => hit.GetProperty("_id").GetString()!,
                hit => hit.GetProperty("_source").GetProperty("content_hash").GetString()!);
    }

    public async Task<IReadOnlySet<int>> GetIndexedSessionsAsync(int legislativePeriod, CancellationToken cancellationToken)
    {
        var query = new
        {
            size = 0,
            query = new { term = new Dictionary<string, int> { ["legislative_period"] = legislativePeriod } },
            aggs = new { sessions = new { terms = new { field = "session", size = MaxSessionsPerPeriod } } },
        };

        var response = await EsRequest.SendAsync(
            http, HttpMethod.Post, $"{names.Index}/_search", JsonSerializer.Serialize(query), EsRequest.JsonContentType, cancellationToken);

        using var document = JsonDocument.Parse(response);
        return document.RootElement.GetProperty("aggregations").GetProperty("sessions").GetProperty("buckets").EnumerateArray()
            .Select(bucket => bucket.GetProperty("key").GetInt32())
            .ToHashSet();
    }

    public async Task IndexAsync(IReadOnlyCollection<Speech> speeches, CancellationToken cancellationToken)
    {
        foreach (var batch in speeches.Chunk(BulkBatchSize))
        {
            var response = await EsRequest.SendAsync(http, HttpMethod.Post, "_bulk", BulkBody(batch), EsRequest.NdjsonContentType, cancellationToken);
            EsRequest.ThrowOnFailedItems(response, "speeches");
        }
    }

    public async Task DeleteAsync(IReadOnlyCollection<string> speechIds, CancellationToken cancellationToken)
    {
        foreach (var batch in speechIds.Chunk(BulkBatchSize))
        {
            var response = await EsRequest.SendAsync(http, HttpMethod.Post, "_bulk", DeleteBody(batch), EsRequest.NdjsonContentType, cancellationToken);
            EsRequest.ThrowOnFailedItems(response, "speeches");
        }
    }

    private string BulkBody(IEnumerable<Speech> speeches)
    {
        var body = new StringBuilder();
        foreach (var speech in speeches)
        {
            var action = new { index = new { _index = names.Index, _id = speech.Id } };
            body.Append(JsonSerializer.Serialize(action)).Append('\n');
            body.Append(JsonSerializer.Serialize(speech, SpeechJson.Options)).Append('\n');
        }

        return body.ToString();
    }

    private string DeleteBody(IEnumerable<string> speechIds)
    {
        var body = new StringBuilder();
        foreach (var id in speechIds)
        {
            var action = new { delete = new { _index = names.Index, _id = id } };
            body.Append(JsonSerializer.Serialize(action)).Append('\n');
        }

        return body.ToString();
    }

    private async Task<bool> IndexExistsAsync(CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Head, names.Index);
        using var response = await http.SendAsync(request, cancellationToken);
        if (response.StatusCode == HttpStatusCode.NotFound)
        {
            return false;
        }

        response.EnsureSuccessStatusCode();
        return true;
    }
}
