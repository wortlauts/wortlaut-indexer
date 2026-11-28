using Wortlaut.Indexer.Sources;

namespace Wortlaut.Indexer.Tests.Sources;

public class ProtocolListingParserTests
{
    [Fact]
    public void ProtocolLinks_AreExtractedOncePerFileInPageOrder()
    {
        const string page = """
            <li><a href="https://www.bundestag.de/resource/blob/1233202/21108.xml" title="Plenarprotokoll der 108. Sitzung">XML</a>
                <a href="https://www.bundestag.de/resource/blob/1233202/21108.xml">Download</a></li>
            <li><a href="https://www.bundestag.de/resource/blob/1233302/21109.xml">XML</a></li>
            <li><a href="https://www.bundestag.de/resource/blob/999/other.pdf">PDF</a></li>
            """;

        var protocols = ProtocolListingParser.Protocols(page);

        Assert.Equal(
            ["https://www.bundestag.de/resource/blob/1233202/21108.xml", "https://www.bundestag.de/resource/blob/1233302/21109.xml"],
            protocols.Select(protocol => protocol.Url.ToString()));
    }

    [Fact]
    public void PageWithoutProtocols_YieldsNoLinks()
    {
        Assert.Empty(ProtocolListingParser.Protocols("<p>Inhalte werden geladen</p>"));
    }

    [Fact]
    public void FileName_IsTheLastSegmentOfTheUrl()
    {
        var protocol = new ProtocolListing(108, Date: null, new Uri("https://www.bundestag.de/resource/blob/1233202/21108.xml"));

        Assert.Equal("21108.xml", protocol.FileName);
    }

    [Fact]
    public void SessionAndDate_AreReadFromTheListedEntry()
    {
        var protocol = Assert.Single(ProtocolListingParser.Protocols(Entry("21112", "Plenarprotokoll der 112. Sitzung von Donnerstag, dem 26. November 2026")));

        Assert.Equal(112, protocol.Session);
        Assert.Equal(new DateOnly(2026, 11, 26), protocol.Date);
    }

    [Theory]
    [InlineData("Plenarprotokoll der 34. Sitzung von Donnerstag, dem 12. Mai2022", "2022-05-12")]
    [InlineData("Plenarprotokoll der 43. Sitzung von Mittwoch, dem 26 . November 2025", "2025-11-26")]
    [InlineData("Plenarprotokoll der 147. Sitzung von Donnerstag, dem 18. Januar 2024 - Teilprotokoll", "2024-01-18")]
    [InlineData("Protokoll der 160. Sitzung von Donnerstag, dem 21. März 2024", "2024-03-21")]
    public void InconsistentTitles_AreStillReadLeniently(string title, string expectedDate)
    {
        var protocol = Assert.Single(ProtocolListingParser.Protocols(Entry("20034", title)));

        Assert.Equal(DateOnly.Parse(expectedDate), protocol.Date);
    }

    [Theory]
    [InlineData("Plenarprotokoll ohne Datum")]
    [InlineData("Plenarprotokoll der 34. Sitzung von Donnerstag, dem 12. Maiabc 2022")]
    [InlineData("Plenarprotokoll der 34. Sitzung von Donnerstag, dem 31. April 2022")]
    public void TitleWithoutAUsableDate_YieldsAnEntryWithoutDate(string title)
    {
        var protocol = Assert.Single(ProtocolListingParser.Protocols(Entry("20034", title)));

        Assert.Null(protocol.Date);
        Assert.Equal(34, protocol.Session);
    }

    private static string Entry(string fileNumber, string title) => $"""
        <a href="https://www.bundestag.de/resource/blob/1238760/{fileNumber}.xml" target="_blank" class="e-linkListItem__anchor">
        <span>
        {title} </span>
        <span role="img"></span>
        </a>
        """;
}
