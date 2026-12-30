namespace MyAspireApp.ApiService.Shipping.Graph;

public interface IPreauthenticatedContentClient
{
    Task<DownloadedSource> DownloadAsync(Stream content, string eTag, long maxBytes, CancellationToken cancellationToken);
}