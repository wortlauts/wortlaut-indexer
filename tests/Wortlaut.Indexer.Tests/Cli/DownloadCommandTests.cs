using Wortlaut.Indexer.Cli;

namespace Wortlaut.Indexer.Tests.Cli;

public class DownloadCommandTests
{
    [Theory]
    [InlineData("19")]
    [InlineData("20")]
    [InlineData("21")]
    public void SupportedLegislativePeriod_IsAccepted(string period)
    {
        var result = DownloadCommand.Create().Parse(["--legislative-period", period]);

        Assert.Empty(result.Errors);
    }

    [Theory]
    [InlineData("5")]
    [InlineData("22")]
    public void UnsupportedLegislativePeriod_IsRejectedWithAClearMessage(string period)
    {
        var result = DownloadCommand.Create().Parse(["--legislative-period", period]);

        var error = Assert.Single(result.Errors);
        Assert.Equal($"The legislative period {period} is not supported. Supported periods: 19, 20, 21.", error.Message);
    }
}
