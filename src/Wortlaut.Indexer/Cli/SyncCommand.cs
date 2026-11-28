using System.CommandLine;
using System.Globalization;
using Wortlaut.Indexer.Indexing;
using Wortlaut.Indexer.Logging;
using Wortlaut.Indexer.Sources;
using Wortlaut.Indexer.Sync;

namespace Wortlaut.Indexer.Cli;

internal static class SyncCommand
{
    public const int CurrentLegislativePeriod = 21;
    public const int DefaultRecheckLast = 10;

    private const string ServiceName = "indexer";
    private const string DateFormat = "yyyy-MM-dd";
    private static readonly TimeSpan PauseBetweenDownloads = TimeSpan.FromSeconds(1);

    public static Command Create()
    {
        var legislativePeriod = new Option<int>("--legislative-period")
        {
            Description = $"Legislative period to synchronise ({string.Join(", ", BundestagProtocolSource.SupportedPeriods)})",
            DefaultValueFactory = _ => CurrentLegislativePeriod,
        };
        legislativePeriod.Validators.Add(result =>
        {
            var value = result.GetValueOrDefault<int>();
            if (!BundestagProtocolSource.SupportedPeriods.Contains(value))
            {
                result.AddError($"The legislative period {value} is not supported.");
            }
        });
        var recheckLast = new Option<int>("--recheck-last")
        {
            Description = "Check the newest n protocols again besides the new ones, because protocols are corrected after the session",
            DefaultValueFactory = _ => DefaultRecheckLast,
        };
        recheckLast.Validators.Add(result =>
        {
            if (result.GetValueOrDefault<int>() < 0)
            {
                result.AddError("The number of protocols to check again cannot be negative.");
            }
        });
        var all = new Option<bool>("--all")
        {
            Description = "Check every protocol of the period (about 100 MB for period 21), not only new and recent ones",
        };
        var from = DateOption("--from", $"Check every protocol of a session on or after this date ({DateFormat}) instead of only new and recent ones");
        var to = DateOption("--to", $"Check every protocol of a session on or before this date ({DateFormat}) instead of only new and recent ones");
        var elasticsearch = new ElasticsearchOptions();

        var command = new Command(
            "sync", "Import the protocols that are new or were corrected since the last run, without keeping the XML files")
        {
            legislativePeriod, recheckLast, all, from, to,
        };
        foreach (var option in elasticsearch.All)
        {
            command.Options.Add(option);
        }

        command.Validators.Add(result =>
        {
            if (ParseDate(result.GetValue(from)) > ParseDate(result.GetValue(to)))
            {
                result.AddError("--from must not be after --to.");
            }
        });

        command.SetAction((parseResult, cancellationToken) => CommandGuard.RunAsync(async () =>
        {
            using var bundestag = BundestagHttpClient.Create();
            using var http = elasticsearch.CreateHttpClient(parseResult);
            var store = new EsSpeechStore(http, elasticsearch.ReadIndexNames(parseResult));
            var sync = new ProtocolSync(new BundestagProtocolSource(bundestag, PauseBetweenDownloads), store, new ProtocolImporter(store));
            var run = new SyncRun(sync, new SyncLog(new EsEventLog(http, ServiceName), TimeProvider.System), TimeProvider.System);
            var options = new SyncOptions(
                parseResult.GetRequiredValue(legislativePeriod),
                parseResult.GetValue(all) ? null : parseResult.GetValue(recheckLast),
                ParseDate(parseResult.GetValue(from)),
                ParseDate(parseResult.GetValue(to)));

            var summary = await run.RunAsync(options, Print, cancellationToken);

            Console.WriteLine(summary);
            if (!summary.Succeeded)
            {
                throw new SyncException($"{summary.ProtocolsFailed} of {summary.ProtocolsChecked} protocols could not be synchronised.");
            }
        }));

        return command;
    }

    private static void Print(SyncStepResult step)
    {
        if (step.Import is { } import)
        {
            Console.WriteLine(import.Describe());
        }
        else
        {
            Console.Error.WriteLine($"{step.Protocol.FileName}: {step.Error}");
        }
    }

    private static Option<string?> DateOption(string name, string description)
    {
        var option = new Option<string?>(name) { Description = description };
        option.Validators.Add(result =>
        {
            var value = result.GetValueOrDefault<string?>();
            if (value is not null && ParseDate(value) is null)
            {
                result.AddError($"'{value}' is not a date in the format {DateFormat}.");
            }
        });
        return option;
    }

    private static DateOnly? ParseDate(string? value) =>
        DateOnly.TryParseExact(value, DateFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out var date) ? date : null;
}
