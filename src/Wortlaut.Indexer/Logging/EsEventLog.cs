using System.Globalization;
using System.Text;
using System.Text.Json;
using Wortlaut.Indexer.Indexing;

namespace Wortlaut.Indexer.Logging;

// Writes into the central log data stream, whose template and retention belong to wortlaut-infra.
public sealed class EsEventLog(HttpClient http, string serviceName, string dataStream = EsEventLog.DefaultDataStream) : IEventLog
{
    public const string DefaultDataStream = "wortlaut-logs";

    private const string InfoLevel = "info";
    private const string ErrorLevel = "error";

    public async Task WriteAsync(IReadOnlyCollection<LogEvent> events, CancellationToken cancellationToken)
    {
        if (events.Count == 0)
        {
            return;
        }

        var response = await EsRequest.SendAsync(
            http, HttpMethod.Post, "_bulk", BulkBody(events), EsRequest.NdjsonContentType, cancellationToken);
        EsRequest.ThrowOnFailedItems(response, "log events");
    }

    private string BulkBody(IEnumerable<LogEvent> events)
    {
        var body = new StringBuilder();
        foreach (var logEvent in events)
        {
            body.Append(JsonSerializer.Serialize(new { create = new { _index = dataStream } })).Append('\n');
            body.Append(JsonSerializer.Serialize(Document(logEvent))).Append('\n');
        }

        return body.ToString();
    }

    private Dictionary<string, object?> Document(LogEvent logEvent)
    {
        var document = new Dictionary<string, object?>
        {
            ["@timestamp"] = logEvent.Timestamp.ToString("O", CultureInfo.InvariantCulture),
            ["service.name"] = serviceName,
            ["log.level"] = logEvent.Outcome == EventOutcome.Failure ? ErrorLevel : InfoLevel,
            ["event.action"] = logEvent.Action,
            ["event.outcome"] = logEvent.Outcome == EventOutcome.Failure ? "failure" : "success",
            ["message"] = logEvent.Message,
        };

        foreach (var (name, value) in logEvent.Fields.Where(field => field.Value is not null))
        {
            document[name] = value;
        }

        return document;
    }
}
