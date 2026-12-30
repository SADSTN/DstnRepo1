using System.Security.Cryptography;

namespace MyAspireApp.ApiService.Shipping.Graph;

public sealed record DriveItemPage(IReadOnlyList<GraphDriveItem> Items, string? NextPageToken);

public sealed record GraphDriveItem(
    string Id,
    string Name,
    long Size,
    DateTimeOffset CreatedDateTime,
    string ETag,
    string ParentReferenceId,
    bool IsFile);

public sealed record ClaimedDriveItem(string ItemId, string ETag, string ParentReferenceId);

public sealed record DownloadedContent(Stream Content, string ETag);

public sealed record DownloadedSource(string Sha256, byte[] Bytes, string ETag)
{
    public static async Task<DownloadedSource> CreateAsync(Stream source, string eTag, CancellationToken cancellationToken)
    {
        using var buffer = new MemoryStream();
        await source.CopyToAsync(buffer, cancellationToken);
        var bytes = buffer.ToArray();
        var hash = Convert.ToHexString(SHA256.HashData(bytes));
        return new DownloadedSource(hash, bytes, eTag);
    }
}