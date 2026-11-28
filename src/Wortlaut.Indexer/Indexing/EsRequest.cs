using System.Text;
using System.Text.Json;

namespace Wortlaut.Indexer.Indexing;

internal static class EsRequest
{
    public const string JsonContentType = "application/json";
    public const string NdjsonContentType = "application/x-ndjson";

    private const int MaxReportedBulkFailures = 3;

    public static async Task<string> SendAsync(
        HttpClient http, HttpMethod method, string path, string? body, string contentType, CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(method, path)
        {
            Content = body is null ? null : new StringContent(body, Encoding.UTF8, contentType),
        };
        using var response = await http.SendAsync(request, cancellationToken);
        var content = await response.Content.ReadAsStringAsync(cancellationToken);

        return response.IsSuccessStatusCode
            ? content
            : throw new EsException($"{method} {path} failed with {(int)response.StatusCode}: {content}");
    }

    public static void ThrowOnFailedItems(string bulkResponse, string documentKind)
    {
        using var document = JsonDocument.Parse(bulkResponse);
        if (!document.RootElement.GetProperty("errors").GetBoolean())
        {
            return;
        }

        var failures = document.RootElement.GetProperty("items").EnumerateArray()
            .Select(item => item.EnumerateObject().Single().Value)
            .Where(result => result.TryGetProperty("error", out _))
            .Select(result => $"{Describe(result)}: {result.GetProperty("error").GetRawText()}")
            .ToList();

        throw new EsException(
            $"{failures.Count} {documentKind} were rejected. First failures: {string.Join("; ", failures.Take(MaxReportedBulkFailures))}");
    }

    private static string? Describe(JsonElement result) =>
        result.TryGetProperty("_id", out var id) && id.ValueKind == JsonValueKind.String
            ? id.GetString()
            : result.GetProperty("_index").GetString();
}
