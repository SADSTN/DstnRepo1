using MyAspireApp.ApiService.Shipping.Graph;

namespace MyAspireApp.ApiService.Shipping.Ingestion;

public interface IIncomingFileSelector
{
    Task<GraphDriveItem?> SelectOldestEligibleAsync(CancellationToken cancellationToken);
}