using System.Threading;
using System.Threading.Tasks;
using FluentAssertions;
using MyAspireApp.ApiService.Shipping.Contracts;
using MyAspireApp.ApiService.Shipping.Graph;
using Xunit;

namespace MyAspireApp.ApiService.Tests.Shipping.Graph;

public sealed class SharePointRoutingServiceTests
{
    [Fact]
    public async Task RouteAsync_returns_confirmed_route_for_processed_and_failed()
    {
        var sut = new SharePointRoutingService();

        var processed = await sut.RouteAsync(new SourceRouteRequest(Guid.NewGuid(), "item-1", "etag-1", SourceRouteDestination.Processed), CancellationToken.None);
        var failed = await sut.RouteAsync(new SourceRouteRequest(Guid.NewGuid(), "item-2", "etag-2", SourceRouteDestination.Failed), CancellationToken.None);

        processed.Confirmed.Should().BeTrue();
        processed.Destination.Should().Be(SourceRouteDestination.Processed);
        failed.Confirmed.Should().BeTrue();
        failed.Destination.Should().Be(SourceRouteDestination.Failed);
    }
}
