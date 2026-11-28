using Wortlaut.Indexer.Sources;

namespace Wortlaut.Indexer.Tests.Sources;

public class ProtocolDownloaderTests
{
    private readonly CancellationToken cancellationToken = TestContext.Current.CancellationToken;
    private readonly FakeProtocolSource source = new();

    public ProtocolDownloaderTests()
    {
        source.Add(1, "2025-03-25", "<protocol 21001/>");
        source.Add(2, "2025-05-06", "<protocol 21002/>");
    }

    [Fact]
    public async Task EveryListedProtocol_IsStoredUnderItsFileName()
    {
        using var directory = new TemporaryDirectory();

        var downloads = await Download(directory);

        Assert.Equal(["21001.xml", "21002.xml"], downloads.Select(download => Path.GetFileName(download.Path)));
        Assert.All(downloads, download => Assert.False(download.WasAlreadyPresent));
        Assert.Equal("<protocol 21001/>", await File.ReadAllTextAsync(Path.Combine(directory.Path, "21001.xml"), cancellationToken));
    }

    [Fact]
    public async Task ProtocolsThatAreAlreadyPresent_AreNotDownloadedAgain()
    {
        using var directory = new TemporaryDirectory();
        await File.WriteAllTextAsync(Path.Combine(directory.Path, "21001.xml"), "existing", cancellationToken);

        var downloads = await Download(directory);

        Assert.True(downloads[0].WasAlreadyPresent);
        Assert.Equal([2], source.OpenedSessions);
        Assert.Equal("existing", await File.ReadAllTextAsync(downloads[0].Path, cancellationToken));
    }

    private Task<List<DownloadedProtocol>> Download(TemporaryDirectory directory) =>
        new ProtocolDownloader(source).DownloadAsync(21, directory.Path, cancellationToken).ToListAsync(cancellationToken).AsTask();
}
