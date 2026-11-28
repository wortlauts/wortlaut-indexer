using System.Globalization;
using System.Text.RegularExpressions;

namespace Wortlaut.Indexer.Sources;

internal static partial class ProtocolListingParser
{
    private static readonly string[] GermanMonths =
    [
        "Januar", "Februar", "März", "April", "Mai", "Juni",
        "Juli", "August", "September", "Oktober", "November", "Dezember",
    ];

    public static IReadOnlyList<ProtocolListing> Protocols(string listingHtml) =>
        ProtocolAnchor().Matches(listingHtml)
            .Select(anchor => new ProtocolListing(
                Session: int.Parse(anchor.Groups["session"].ValueSpan, CultureInfo.InvariantCulture),
                Date: DateIn(anchor.Groups["title"].Value),
                Url: new Uri(anchor.Groups["url"].Value)))
            .DistinctBy(protocol => protocol.FileName)
            .ToList();

    // The titles are hand-written and inconsistent ("12. Mai2022", "26 . November 2025"), so the date is read leniently.
    private static DateOnly? DateIn(string title)
    {
        var match = SessionDate().Match(title);
        if (!match.Success)
        {
            return null;
        }

        var month = Array.IndexOf(GermanMonths, match.Groups["month"].Value) + 1;
        if (month == 0)
        {
            return null;
        }

        var isoDate = $"{match.Groups["year"].Value}-{month:00}-{match.Groups["day"].Value.PadLeft(2, '0')}";
        return DateOnly.TryParseExact(isoDate, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date) ? date : null;
    }

    [GeneratedRegex(
        @"<a\s[^>]*href=""(?<url>https://www\.bundestag\.de/resource/blob/\d+/\d+?(?<session>\d{3})\.xml)""[^>]*>(?<title>.*?)</a>",
        RegexOptions.Singleline)]
    private static partial Regex ProtocolAnchor();

    [GeneratedRegex(@"dem\s+(?<day>\d{1,2})\s*\.\s*(?<month>\p{L}+)\s*(?<year>\d{4})")]
    private static partial Regex SessionDate();
}
