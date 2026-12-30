using Microsoft.Extensions.Options;
using MyAspireApp.ApiService.Shipping.Configuration;
using MyAspireApp.ApiService.Shipping.Control;
using MyAspireApp.ApiService.Shipping.Graph;

namespace MyAspireApp.ApiService.Shipping.Ingestion;

public sealed class ClaimCoordinator(ISharePointGraphClient graphClient, IRunControlStore runControlStore, IOptions<ShippingOptions> shippingOptions)
{
    private readonly ISharePointGraphClient _graphClient = graphClient;
    private readonly IRunControlStore _runControlStore = runControlStore;
    private readonly ShippingOptions _shippingOptions = shippingOptions.Value;

    public async Task<ClaimedDriveItem> ClaimAsync(Guid runId, GraphDriveItem item, CancellationToken cancellationToken)
    {
        var manifest = new RunManifest(runId, _shippingOptions.Graph.DriveId, item.Id, item.ETag, null, DateTimeOffset.UtcNow, RunState.Reserved, null, null, null, null, 0);
        await _runControlStore.UpsertRunManifestAsync(manifest, cancellationToken);

        var claimed = await _graphClient.ClaimAsync(_shippingOptions.Graph.DriveId, item.Id, item.ETag, _shippingOptions.Graph.ProcessingFolderId, cancellationToken);

        await _runControlStore.UpsertRunManifestAsync(manifest with { SourceETag = claimed.ETag, State = RunState.Processing }, cancellationToken);
        return claimed;
    }
}