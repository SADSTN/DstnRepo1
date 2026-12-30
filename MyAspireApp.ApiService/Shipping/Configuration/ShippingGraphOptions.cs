namespace MyAspireApp.ApiService.Shipping.Configuration;

public sealed class ShippingGraphOptions
{
    public string SiteId { get; set; } = "<SHAREPOINT_SITE_ID>";
    public string DriveId { get; set; } = "<SHAREPOINT_DRIVE_ID>";
    public string IncomingFolderId { get; set; } = "<INCOMING_FOLDER_ID>";
    public string ProcessingFolderId { get; set; } = "<PROCESSING_FOLDER_ID>";
    public string ProcessedFolderId { get; set; } = "<PROCESSED_FOLDER_ID>";
    public string FailedFolderId { get; set; } = "<FAILED_FOLDER_ID>";
    public string ResultsFolderId { get; set; } = "<RESULTS_FOLDER_ID>";
    public string ControlLocation { get; set; } = "<RESTRICTED_CONTROL_LOCATION>";

    public bool HasPlaceholders() =>
        Values().Any(static value => string.IsNullOrWhiteSpace(value) || value.StartsWith('<') || value.EndsWith('>'));

    private IEnumerable<string> Values()
    {
        yield return SiteId;
        yield return DriveId;
        yield return IncomingFolderId;
        yield return ProcessingFolderId;
        yield return ProcessedFolderId;
        yield return FailedFolderId;
        yield return ResultsFolderId;
        yield return ControlLocation;
    }
}