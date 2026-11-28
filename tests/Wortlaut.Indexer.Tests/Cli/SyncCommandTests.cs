using Wortlaut.Indexer.Cli;

namespace Wortlaut.Indexer.Tests.Cli;

public class SyncCommandTests
{
    [Fact]
    public void WithoutOptions_SynchronisesTheCurrentPeriodAndChecksTheNewestProtocolsAgain()
    {
        var result = SyncCommand.Create().Parse([]);

        Assert.Empty(result.Errors);
        Assert.Equal(21, result.GetValue<int>("--legislative-period"));
        Assert.Equal(10, result.GetValue<int>("--recheck-last"));
        Assert.False(result.GetValue<bool>("--all"));
    }

    [Fact]
    public void AllProtocols_CanBeCheckedOnRequest()
    {
        var result = SyncCommand.Create().Parse(["--all"]);

        Assert.Empty(result.Errors);
        Assert.True(result.GetValue<bool>("--all"));
    }

    [Fact]
    public void DateRange_IsAcceptedInIsoFormat()
    {
        var result = SyncCommand.Create().Parse(["--from", "2026-11-01", "--to", "2026-11-30"]);

        Assert.Empty(result.Errors);
    }

    [Theory]
    [InlineData("01.11.2026")]
    [InlineData("2026-13-01")]
    [InlineData("yesterday")]
    public void DateThatIsNotInIsoFormat_IsRejected(string date)
    {
        var result = SyncCommand.Create().Parse(["--from", date]);

        Assert.NotEmpty(result.Errors);
    }

    [Fact]
    public void DateRangeThatEndsBeforeItStarts_IsRejected()
    {
        var result = SyncCommand.Create().Parse(["--from", "2026-11-30", "--to", "2026-11-01"]);

        Assert.NotEmpty(result.Errors);
    }

    [Theory]
    [InlineData("18")]
    [InlineData("22")]
    public void UnsupportedLegislativePeriod_IsRejected(string period)
    {
        var result = SyncCommand.Create().Parse(["--legislative-period", period]);

        Assert.NotEmpty(result.Errors);
    }

    [Fact]
    public void NegativeRecheckCount_IsRejected()
    {
        var result = SyncCommand.Create().Parse(["--recheck-last", "-1"]);

        Assert.NotEmpty(result.Errors);
    }

    [Fact]
    public void ElasticsearchUrl_ThatIsNoHttpAddress_IsRejected()
    {
        var result = SyncCommand.Create().Parse(["--elasticsearch", "ftp://localhost"]);

        Assert.NotEmpty(result.Errors);
    }
}
