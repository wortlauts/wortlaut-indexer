using System.Runtime.CompilerServices;

namespace Wortlaut.Indexer.Sources;

public sealed class ProtocolDownloader(IProtocolSource source)
{
    public async IAsyncEnumerable<DownloadedProtocol> DownloadAsync(
        int legislativePeriod,
        string targetDirectory,
        [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        Directory.CreateDirectory(targetDirectory);

        await foreach (var protocol in source.ListAsync(legislativePeriod, cancellationToken))
        {
            var path = Path.Combine(targetDirectory, protocol.FileName);
            if (File.Exists(path))
            {
                yield return new DownloadedProtocol(path, WasAlreadyPresent: true);
                continue;
            }

            await DownloadFileAsync(protocol, path, cancellationToken);
            yield return new DownloadedProtocol(path, WasAlreadyPresent: false);
        }
    }

    private async Task DownloadFileAsync(ProtocolListing protocol, string path, CancellationToken cancellationToken)
    {
        var temporaryPath = path + ".part";
        await using (var content = await source.OpenAsync(protocol, cancellationToken))
        await using (var target = File.Create(temporaryPath))
        {
            await content.CopyToAsync(target, cancellationToken);
        }

        File.Move(temporaryPath, path);
    }
}
