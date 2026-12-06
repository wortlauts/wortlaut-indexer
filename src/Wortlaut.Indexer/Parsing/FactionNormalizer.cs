namespace Wortlaut.Indexer.Parsing;

internal static class FactionNormalizer
{
    private static readonly string[] CanonicalFactions =
    [
        "CDU/CSU",
        "SPD",
        "AfD",
        "FDP",
        "BSW",
        "BÜNDNIS 90/DIE GRÜNEN",
        "Die Linke",
        "fraktionslos",
    ];

    // Only parliamentary groups count. Other values, such as the state a Bundesrat member represents, are no faction.
    public static string? Normalize(string? faction)
    {
        if (string.IsNullOrWhiteSpace(faction))
        {
            return null;
        }

        var normalized = TextNormalizer.Normalize(faction);
        return CanonicalFactions.FirstOrDefault(canonical =>
            string.Equals(canonical, normalized, StringComparison.OrdinalIgnoreCase));
    }

    public static bool IsMergedFromSeveral(string? faction)
    {
        if (string.IsNullOrWhiteSpace(faction))
        {
            return false;
        }

        var normalized = TextNormalizer.Normalize(faction);
        return !IsCanonical(normalized) && IsRunOfCanonicalFactions(normalized);
    }

    private static bool IsCanonical(string text) =>
        CanonicalFactions.Any(canonical => string.Equals(canonical, text, StringComparison.OrdinalIgnoreCase));

    private static bool IsRunOfCanonicalFactions(string text) =>
        text.Length == 0 || CanonicalFactions.Any(canonical =>
            text.StartsWith(canonical, StringComparison.OrdinalIgnoreCase)
            && IsRunOfCanonicalFactions(text[canonical.Length..]));
}
