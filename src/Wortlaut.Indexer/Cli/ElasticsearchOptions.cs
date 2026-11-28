using System.CommandLine;
using Wortlaut.Indexer.Indexing;

namespace Wortlaut.Indexer.Cli;

internal sealed class ElasticsearchOptions
{
    private const string UrlVariable = "ELASTICSEARCH_URL";
    private const string UsernameVariable = "ELASTICSEARCH_USERNAME";
    private const string PasswordVariable = "ELASTICSEARCH_PASSWORD";
    private const string DefaultUrl = "http://localhost:9200";
    private static readonly TimeSpan RequestTimeout = TimeSpan.FromMinutes(2);

    private readonly Option<string> url = new("--elasticsearch")
    {
        Description = $"Elasticsearch base URL (default: the {UrlVariable} environment variable, else {DefaultUrl})",
        DefaultValueFactory = _ => Environment.GetEnvironmentVariable(UrlVariable) ?? DefaultUrl,
    };

    private readonly Option<string?> username = new("--elasticsearch-username")
    {
        Description = $"User to log in with. The password is read from the {PasswordVariable} environment variable",
        DefaultValueFactory = _ => Environment.GetEnvironmentVariable(UsernameVariable),
    };

    private readonly Option<string> index = new("--index")
    {
        Description = "Index to write to",
        DefaultValueFactory = _ => new IndexNames().Index,
    };

    private readonly Option<string> alias = new("--alias")
    {
        Description = "Alias that points to the index",
        DefaultValueFactory = _ => new IndexNames().Alias,
    };

    public ElasticsearchOptions()
    {
        url.Validators.Add(result =>
        {
            var value = result.GetValueOrDefault<string>();
            if (!Uri.TryCreate(value, UriKind.Absolute, out var uri) || uri.Scheme is not ("http" or "https"))
            {
                result.AddError($"'{value}' is not a valid http or https URL.");
            }
        });
    }

    public IEnumerable<Option> All => [url, username, index, alias];

    public HttpClient CreateHttpClient(ParseResult parseResult)
    {
        var credentials = EsCredentials.From(parseResult.GetValue(username), Environment.GetEnvironmentVariable(PasswordVariable));
        return EsHttpClient.Create(new Uri(parseResult.GetRequiredValue(url)), credentials, RequestTimeout);
    }

    public IndexNames ReadIndexNames(ParseResult parseResult) =>
        new(parseResult.GetRequiredValue(index), parseResult.GetRequiredValue(alias));
}
