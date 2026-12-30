using MyAspireApp.ApiService.Shipping.Graph;

namespace MyAspireApp.ApiService.Shipping.Ingestion;

public sealed class IncomingFileSelector(ISharePointGraphClient graphClient) : IIncomingFileSelector
{
    private readonly ISharePointGraphClient _graphClient = graphClient;

    public async Task<GraphDriveItem?> SelectOldestEligibleAsync(CancellationToken cancellationToken)
    {
        var candidates = new List<GraphDriveItem>();
        string? pageToken = null;

        do
        {
            var page = await _graphClient.GetIncomingPageAsync(pageToken, cancellationToken);
            candidates.AddRange(page.Items.Where(static item => item.IsFile && item.Name.EndsWith(".csv", StringComparison.OrdinalIgnoreCase)));
            pageToken = page.NextPageToken;
        }
        while (pageToken is not null);

        return candidates
            .OrderBy(static item => item.CreatedDateTime)
            .ThenBy(static item => item.Id, StringComparer.Ordinal)
            .FirstOrDefault();
    }
}