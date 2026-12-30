namespace MyAspireApp.ApiService.Shipping.Graph;

public interface ISharePointGraphClient
{
    Task<DriveItemPage> GetIncomingPageAsync(string? pageToken, CancellationToken cancellationToken);
    Task<ClaimedDriveItem> ClaimAsync(string driveId, string itemId, string eTag, string destinationFolderId, CancellationToken cancellationToken);
    Task<DownloadedContent> DownloadAsync(string driveId, string itemId, CancellationToken cancellationToken);
    Task<GraphDriveItem?> GetItemAsync(string driveId, string itemId, CancellationToken cancellationToken);
}