namespace MyAspireApp.ApiService.Shipping.Graph;

public sealed class PreauthenticatedContentClient : IPreauthenticatedContentClient
{
    public async Task<DownloadedSource> DownloadAsync(Stream content, string eTag, long maxBytes, CancellationToken cancellationToken)
    {
        using var bounded = new MemoryStream();
        var buffer = new byte[81920];
        long total = 0;

        while (true)
        {
            var read = await content.ReadAsync(buffer.AsMemory(0, buffer.Length), cancellationToken);
            if (read == 0)
            {
                break;
            }

            total += read;
            if (total > maxBytes)
            {
                throw new InvalidDataException("Input exceeded the configured byte limit.");
            }

            await bounded.WriteAsync(buffer.AsMemory(0, read), cancellationToken);
        }

        bounded.Position = 0;
        return await DownloadedSource.CreateAsync(bounded, eTag, cancellationToken);
    }
}