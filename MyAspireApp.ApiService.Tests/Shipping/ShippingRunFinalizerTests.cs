using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using FluentAssertions;
using MyAspireApp.ApiService.Shipping.Contracts;
using MyAspireApp.ApiService.Shipping.Control;
using MyAspireApp.ApiService.Shipping.Csv;
using MyAspireApp.ApiService.Shipping.Graph;
using MyAspireApp.ApiService.Shipping.Hosting;
using MyAspireApp.ApiService.Tests.Fakes;
using Xunit;

namespace MyAspireApp.ApiService.Tests.Shipping.Hosting;

public sealed class ShippingRunFinalizerTests
{
    [Fact]
    public async Task FinalizeAsync_routes_file_level_failures_to_failed_without_publishing()
    {
        var runId = Guid.NewGuid();
        var store = new FakeRunControlStore();
        await store.UpsertRunManifestAsync(new RunManifest(runId, "drive", "item-1", "etag-1", null, DateTimeOffset.UtcNow, RunState.Processing, null, null, null, null, 0), CancellationToken.None);

        var publisher = new TrackingPublisher();
        var router = new TrackingRouter();
        var sut = new ShippingRunFinalizer(store, new ResultCsvWriter(), publisher, router);

        var state = await sut.FinalizeAsync(runId, "orders.csv", "item-1", "etag-1", DateTimeOffset.UtcNow, new FileValidationFailure("Malformed", "Malformed input", "item-1", "orders.csv"), [], CancellationToken.None);
        var manifest = store.RunManifests.Single(x => x.RunId == runId);

        publisher.PublishCalls.Should().Be(0);
        router.LastRequest!.Destination.Should().Be(SourceRouteDestination.Failed);
        state.State.Should().Be(RunState.Failed);
        manifest.State.Should().Be(RunState.Failed);
    }

    [Fact]
    public async Task FinalizeAsync_writes_results_and_routes_processed_for_partial_row_failures()
    {
        var runId = Guid.NewGuid();
        var store = new FakeRunControlStore();
        await store.UpsertRunManifestAsync(new RunManifest(runId, "drive", "item-1", "etag-1", null, DateTimeOffset.UtcNow, RunState.Processing, null, null, null, null, 0), CancellationToken.None);

        var results = new[]
        {
            new UpsEstimateResult(runId, 2, CreateFields("S-2", "C-2", "2 Main", "Austin", "TX", "73301", "US", "2026-12-31"), null, new UpsEstimateFailure("NoQuote", "No quote", false)),
            new UpsEstimateResult(runId, 1, CreateFields("S-1", "C-1", "1 Main", "Dallas", "TX", "75001", "US", "2026-12-30"), new UpsEstimateSuccess(9.99m, "USD", new DateOnly(2027, 1, 3), false), null)
        };

        var publisher = new TrackingPublisher();
        var router = new TrackingRouter();
        var sut = new ShippingRunFinalizer(store, new ResultCsvWriter(), publisher, router);

        var state = await sut.FinalizeAsync(runId, "orders.csv", "item-1", "etag-1", new DateTimeOffset(2026, 12, 30, 1, 2, 3, TimeSpan.Zero), null, results, CancellationToken.None);
        var manifest = store.RunManifests.Single(x => x.RunId == runId);
        var csv = System.Text.Encoding.UTF8.GetString(publisher.LastPayload!.Content).Replace("\r\n", "\n");

        publisher.PublishCalls.Should().Be(1);
        router.LastRequest!.Destination.Should().Be(SourceRouteDestination.Processed);
        csv.IndexOf("S-1", StringComparison.Ordinal).Should().BeLessThan(csv.IndexOf("S-2", StringComparison.Ordinal));
        csv.Should().Contain(",9.99,2027-01-03,");
        csv.Should().Contain(",,,No quote");
        state.State.Should().Be(RunState.SourceRouted);
        manifest.State.Should().Be(RunState.SourceRouted);
        manifest.ResultItemId.Should().NotBeNullOrWhiteSpace();
    }

    [Fact]
    public async Task FinalizeAsync_marks_failure_routing_pending_when_processed_move_not_confirmed()
    {
        var runId = Guid.NewGuid();
        var store = new FakeRunControlStore();
        await store.UpsertRunManifestAsync(new RunManifest(runId, "drive", "item-1", "etag-1", null, DateTimeOffset.UtcNow, RunState.Processing, null, null, null, null, 0), CancellationToken.None);
        var results = new[]
        {
            new UpsEstimateResult(runId, 1, CreateFields("S-1", "C-1", "1 Main", "Dallas", "TX", "75001", "US", "2026-12-30"), new UpsEstimateSuccess(9.99m, "USD", new DateOnly(2027, 1, 3), false), null)
        };

        var router = new TrackingRouter { Confirmed = false };
        var sut = new ShippingRunFinalizer(store, new ResultCsvWriter(), new TrackingPublisher(), router);

        var state = await sut.FinalizeAsync(runId, "orders.csv", "item-1", "etag-1", DateTimeOffset.UtcNow, null, results, CancellationToken.None);
        var manifest = store.RunManifests.Single(x => x.RunId == runId);

        state.IsPending.Should().BeTrue();
        state.State.Should().Be(RunState.FailureRouting);
        manifest.State.Should().Be(RunState.FailureRouting);
    }

    [Fact]
    public async Task FinalizeAsync_retries_processed_routing_when_result_already_written()
    {
        var runId = Guid.NewGuid();
        var store = new FakeRunControlStore();
        await store.UpsertRunManifestAsync(new RunManifest(runId, "drive", "item-1", "etag-1", null, DateTimeOffset.UtcNow, RunState.ResultWritten, "result.csv", 10, "sha", "result-item-id", 1), CancellationToken.None);

        var router = new TrackingRouter();
        var sut = new ShippingRunFinalizer(store, new ResultCsvWriter(), new TrackingPublisher(), router);

        var state = await sut.FinalizeAsync(runId, "orders.csv", "item-1", "etag-1", DateTimeOffset.UtcNow, null, [], CancellationToken.None);
        var manifest = store.RunManifests.Single(x => x.RunId == runId);

        router.LastRequest!.Destination.Should().Be(SourceRouteDestination.Processed);
        state.State.Should().Be(RunState.SourceRouted);
        manifest.State.Should().Be(RunState.SourceRouted);
    }

    [Fact]
    public async Task FinalizeAsync_supersedes_interrupted_publishing_run_without_republishing()
    {
        var runId = Guid.NewGuid();
        var store = new FakeRunControlStore();
        await store.UpsertRunManifestAsync(new RunManifest(runId, "drive", "item-1", "etag-1", null, DateTimeOffset.UtcNow, RunState.Publishing, "result.csv", 10, "sha", null, 1), CancellationToken.None);

        var publisher = new TrackingPublisher();
        var sut = new ShippingRunFinalizer(store, new ResultCsvWriter(), publisher, new TrackingRouter());

        var state = await sut.FinalizeAsync(runId, "orders.csv", "item-1", "etag-1", DateTimeOffset.UtcNow, null, [], CancellationToken.None);
        var manifest = store.RunManifests.Single(x => x.RunId == runId);

        publisher.PublishCalls.Should().Be(0);
        state.State.Should().Be(RunState.Superseded);
        state.IsPending.Should().BeTrue();
        manifest.State.Should().Be(RunState.Superseded);
    }

    private sealed class TrackingPublisher : ISharePointResultPublisher
    {
        public int PublishCalls { get; private set; }

        public ResultFilePayload? LastPayload { get; private set; }

        public Task<PublishedResult> PublishAsync(ResultPublishIntent intent, ResultFilePayload payload, CancellationToken cancellationToken)
        {
            PublishCalls++;
            LastPayload = payload;
            return Task.FromResult(new PublishedResult(intent.RunId, payload.FileName, "result-item-id", payload.Sha256Hex, payload.Size));
        }
    }

    private sealed class TrackingRouter : ISharePointRoutingService
    {
        public bool Confirmed { get; set; } = true;

        public SourceRouteRequest? LastRequest { get; private set; }

        public Task<SourceRouteResult> RouteAsync(SourceRouteRequest request, CancellationToken cancellationToken)
        {
            LastRequest = request;
            return Task.FromResult(new SourceRouteResult(request.RunId, request.Destination, Confirmed, request.SourceItemId));
        }
    }

    private static Dictionary<string, string> CreateFields(string salesId, string custAccount, string street, string city, string state, string zip, string country, string shipmentDate)
        => new()
        {
            ["SalesId"] = salesId,
            ["CustAccount"] = custAccount,
            ["DeliveryAddressStreet"] = street,
            ["DeliveryAddressCity"] = city,
            ["DeliveryAddressState"] = state,
            ["DeliveryAddressZipcode"] = zip,
            ["DeliveryAddressCountry"] = country,
            ["ShipmentDate"] = shipmentDate
        };
}