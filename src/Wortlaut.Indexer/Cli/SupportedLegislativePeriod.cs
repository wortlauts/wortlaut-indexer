using System.CommandLine.Parsing;
using Wortlaut.Indexer.Sources;

namespace Wortlaut.Indexer.Cli;

internal static class SupportedLegislativePeriod
{
    public static void Validate(OptionResult result)
    {
        var value = result.GetValueOrDefault<int>();
        if (!BundestagProtocolSource.SupportedPeriods.Contains(value))
        {
            result.AddError(
                $"The legislative period {value} is not supported. Supported periods: {string.Join(", ", BundestagProtocolSource.SupportedPeriods)}.");
        }
    }
}
