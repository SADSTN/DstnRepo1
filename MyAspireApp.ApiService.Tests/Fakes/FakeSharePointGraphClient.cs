using MyAspireApp.ApiService.Shipping.Graph;

namespace MyAspireApp.ApiService.Tests.Fakes;

internal sealed class FakeSharePointGraphClient : ISharePointGraphClient
{
    private readonly Queue<DriveItemPage> _pages = new();

    public GraphDriveItem? CurrentItem { get; set; }
    public DownloadedContent DownloadedContent { get; set; } = new(new MemoryStream(Array.Empty<byte>()), "etag-1");
    public int ClaimCalls { get; private set; }

    public void EnqueuePage(DriveItemPage page) => _pages.Enqueue(page);

    public Task<DriveItemPage> GetIncomingPageAsync(string? pageToken, CancellationToken cancellationToken)
        => Task.FromResult(_pages.Dequeue());

    public Task<ClaimedDriveItem> ClaimAsync(string driveId, string itemId, string eTag, string destinationFolderId, CancellationToken cancellationToken)
    {
        ClaimCalls++;
        CurrentItem ??= new GraphDriveItem(itemId, "orders.csv", 10, DateTimeOffset.UtcNow, eTag, destinationFolderId, true);
        return Task.FromResult(new ClaimedDriveItem(itemId, eTag, destinationFolderId));
    }

    public Task<DownloadedContent> DownloadAsync(string driveId, string itemId, CancellationToken cancellationToken)
        => Task.FromResult(DownloadedContent);

    public Task<GraphDriveItem?> GetItemAsync(string driveId, string itemId, CancellationToken cancellationToken)
        => Task.FromResult(CurrentItem);
}