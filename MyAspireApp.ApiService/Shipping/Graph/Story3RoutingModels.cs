namespace MyAspireApp.ApiService.Shipping.Graph;

public sealed record ResultFilePayload(string FileName, byte[] Content, string Sha256Hex)
{
    public long Size => Content.LongLength;
}

public sealed record ResultPublishIntent(Guid RunId, string ResultFileName, long ExpectedSize, string ExpectedSha256Hex);

public sealed record PublishedResult(Guid RunId, string ResultFileName, string ResultItemId, string Sha256Hex, long Size);

public enum SourceRouteDestination
{
    Processed = 0,
    Failed = 1
}

public sealed record SourceRouteRequest(Guid RunId, string SourceItemId, string SourceETag, SourceRouteDestination Destination);

public sealed record SourceRouteResult(Guid RunId, SourceRouteDestination Destination, bool Confirmed, string? FinalItemId = null);