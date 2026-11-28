using System.Net.Http.Headers;

namespace Wortlaut.Indexer.Sources;

public static class BundestagHttpClient
{
    private const string ClientName = "wortlaut-indexer";

    public static HttpClient Create()
    {
        var http = new HttpClient();
        http.DefaultRequestHeaders.UserAgent.Add(new ProductInfoHeaderValue(ClientName, "1.0"));
        return http;
    }
}
