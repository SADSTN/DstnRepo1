namespace MyAspireApp.ApiService.Shipping.Control;

public enum RunState
{
    Reserved,
    Processing,
    Publishing,
    ResultWritten,
    SourceRouted,
    FailureRouting,
    Failed,
    Superseded
}

public sealed record AdmissionRecord(AdmissionKey Key, string SourceDriveId, string SourceItemId, Guid InitialRunId, DateTimeOffset CreatedAtUtc);

public sealed record RunManifest(
    Guid RunId,
    string SourceDriveId,
    string SourceItemId,
    string? SourceETag,
    string? SourceSha256,
    DateTimeOffset StartedAtUtc,
    RunState State,
    string? ResultName,
    long? ExpectedResultSize,
    string? ExpectedResultSha256,
    string? ResultItemId,
    int RowCount);

public sealed record ClaimIntent(Guid RunId, string SourceDriveId, string SourceItemId, string SourceETag, string DestinationFolderId);