using Wortlaut.Indexer.Parsing;

namespace Wortlaut.Indexer.Tests.Parsing;

public class FactionNormalizerTests
{
    [Theory]
    [InlineData("CDU/CSU", "CDU/CSU")]
    [InlineData("BÜNDNIS 90/DIE GRÜNEN", "BÜNDNIS 90/DIE GRÜNEN")]
    [InlineData("DIE LINKE", "Die Linke")]
    [InlineData("Die Linke", "Die Linke")]
    [InlineData("Fraktionslos", "fraktionslos")]
    [InlineData("fraktionslos", "fraktionslos")]
    public void Faction_IsMappedToItsCanonicalSpelling(string raw, string expected)
    {
        Assert.Equal(expected, FactionNormalizer.ParliamentaryGroupOrNull(raw));
    }

    [Theory]
    [InlineData("Bremen")]
    [InlineData("Unbekannte Gruppe")]
    [InlineData("SPDCDU/CSU")]
    public void ValueThatIsNoParliamentaryGroup_IsNoFaction(string raw)
    {
        Assert.Null(FactionNormalizer.ParliamentaryGroupOrNull(raw));
    }

    [Theory]
    [InlineData("SPDCDU/CSU")]
    [InlineData("AfDFDP")]
    [InlineData("cdu/csuSPD")]
    public void SeveralFactionsRunTogether_AreRecognisedAsMerged(string raw)
    {
        Assert.True(FactionNormalizer.IsMergedFromSeveral(raw));
    }

    [Theory]
    [InlineData("SPD")]
    [InlineData("CDU/CSU")]
    [InlineData("Bremen")]
    [InlineData("")]
    [InlineData(null)]
    public void SingleOrUnknownFaction_IsNotMerged(string? raw)
    {
        Assert.False(FactionNormalizer.IsMergedFromSeveral(raw));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("  ")]
    public void MissingFaction_StaysMissing(string? raw)
    {
        Assert.Null(FactionNormalizer.ParliamentaryGroupOrNull(raw));
    }
}
