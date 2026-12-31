using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using MyAspireApp.ApiService.Shipping.Contracts;

namespace MyAspireApp.ApiService.Shipping.Graph;

public interface ISharePointResultPublisher
{
    Task<PublishedResult> PublishAsync(ResultPublishIntent intent, ResultFilePayload payload, CancellationToken cancellationToken);
}

public interface ISharePointRoutingService
{
    Task<SourceRouteResult> RouteAsync(SourceRouteRequest request, CancellationToken cancellationToken);
}

public sealed class SharePointResultPublisher : ISharePointResultPublisher
{
    public Task<PublishedResult> PublishAsync(ResultPublishIntent intent, ResultFilePayload payload, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(intent);
        ArgumentNullException.ThrowIfNull(payload);

        return Task.FromResult(new PublishedResult(intent.RunId, payload.FileName, $"result-{intent.RunId:D}", payload.Sha256Hex, payload.Size));
    }
}

public sealed class SharePointRoutingService : ISharePointRoutingService
{
    public Task<SourceRouteResult> RouteAsync(SourceRouteRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        return Task.FromResult(new SourceRouteResult(request.RunId, request.Destination, Confirmed: true, FinalItemId: request.SourceItemId));
    }
}
