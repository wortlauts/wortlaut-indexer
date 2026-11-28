using System.CommandLine;
using Wortlaut.Indexer.Indexing;

namespace Wortlaut.Indexer.Cli;

internal static class ImportCommand
{
    public static Command Create()
    {
        var source = new Option<DirectoryInfo>("--source")
        {
            Description = "Directory with the protocol XML files",
            DefaultValueFactory = _ => new DirectoryInfo(DownloadCommand.DefaultTargetDirectory),
        };
        var legislativePeriod = new Option<int?>("--legislative-period")
        {
            Description = "Only import protocols of this legislative period",
        };
        var elasticsearch = new ElasticsearchOptions();

        var command = new Command("import", "Parse protocols and write their speeches to Elasticsearch")
        {
            source, legislativePeriod,
        };
        foreach (var option in elasticsearch.All)
        {
            command.Options.Add(option);
        }

        command.SetAction((parseResult, cancellationToken) => CommandGuard.RunAsync(async () =>
        {
            using var http = elasticsearch.CreateHttpClient(parseResult);
            var importer = new ProtocolImporter(new EsSpeechStore(http, elasticsearch.ReadIndexNames(parseResult)));
            var files = parseResult.GetRequiredValue(source).EnumerateFiles("*.xml").Select(file => file.FullName).Order();

            var protocols = 0;
            var written = 0;
            await foreach (var result in importer.ImportAsync(files, parseResult.GetValue(legislativePeriod), cancellationToken))
            {
                protocols++;
                written += result.WrittenCount;
                Console.WriteLine(result.Describe());
            }

            Console.WriteLine($"Done: {protocols} protocols, {written} speeches written");
        }));

        return command;
    }
}
