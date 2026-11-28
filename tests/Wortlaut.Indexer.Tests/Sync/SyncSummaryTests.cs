using Wortlaut.Indexer.Indexing;
using Wortlaut.Indexer.Parsing;
using Wortlaut.Indexer.Sources;
using Wortlaut.Indexer.Sync;

namespace Wortlaut.Indexer.Tests.Sync;

public class SyncSummaryTests
{
    private static readonly ProtocolListing Protocol = new(112, Date: null, new Uri("https://example.org/21112.xml"));

    [Fact]
    public void Summary_AddsUpTheStepsAndDescribesThem()
    {
        var summary = new SyncSummary();
        summary.Add(Imported(speeches: 10, added: 4, updated: 2, removed: 1));
        summary.Add(Imported(speeches: 5, added: 0, updated: 1, removed: 0));
        summary.Add(new SyncStepResult(Protocol, Import: null, Error: "503"));

        Assert.False(summary.Succeeded);
        Assert.Equal(
            "Done: 3 protocols checked, 7 speeches written (4 new, 3 updated), 1 removed, 1 failed",
            summary.ToString());
    }

    [Fact]
    public void WithoutFailedProtocols_TheSummarySucceeded()
    {
        var summary = new SyncSummary();
        summary.Add(Imported(speeches: 1, added: 0, updated: 0, removed: 0));

        Assert.True(summary.Succeeded);
    }

    private static SyncStepResult Imported(int speeches, int added, int updated, int removed) =>
        new(Protocol, new ProtocolImportResult(new ProtocolHeader(21, 112, new DateOnly(2026, 11, 26)), speeches, added, updated, removed), Error: null);
}
