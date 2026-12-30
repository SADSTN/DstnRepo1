using Microsoft.Extensions.Options;
using MyAspireApp.ApiService.Shipping.Configuration;

namespace MyAspireApp.ApiService.Shipping.Graph;

public sealed class SharePointGraphClient(HttpClient httpClient, IOptions<ShippingOptions> shippingOptions) : ISharePointGraphClient
{
    private readonly HttpClient _httpClient = httpClient;
    private readonly ShippingOptions _shippingOptions = shippingOptions.Value;

    public Task<DriveItemPage> GetIncomingPageAsync(string? pageToken, CancellationToken cancellationToken)
        => Task.FromResult(new DriveItemPage([], null));

    public Task<ClaimedDriveItem> ClaimAsync(string driveId, string itemId, string eTag, string destinationFolderId, CancellationToken cancellationToken)
        => Task.FromResult(new ClaimedDriveItem(itemId, eTag, destinationFolderId));

    public Task<DownloadedContent> DownloadAsync(string driveId, string itemId, CancellationToken cancellationToken)
        => Task.FromResult(new DownloadedContent(Stream.Null, string.Empty));

    public Task<GraphDriveItem?> GetItemAsync(string driveId, string itemId, CancellationToken cancellationToken)
        => Task.FromResult<GraphDriveItem?>(null);
}