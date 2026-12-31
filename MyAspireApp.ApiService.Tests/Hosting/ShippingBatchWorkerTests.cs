using System.Text;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using FrameworkOptions = Microsoft.Extensions.Options.Options;
using MyAspireApp.ApiService.Shipping.Configuration;
using MyAspireApp.ApiService.Shipping.Control;
using MyAspireApp.ApiService.Shipping.Csv;
using MyAspireApp.ApiService.Shipping.Graph;
using MyAspireApp.ApiService.Shipping.Hosting;
using MyAspireApp.ApiService.Shipping.Ingestion;
using MyAspireApp.ApiService.Tests.Fakes;
using Xunit;

namespace MyAspireApp.ApiService.Tests.Hosting;

public sealed class ShippingBatchWorkerTests
{
    [Fact]
    public async Task DoesNotCreateSecondAdmissionOnRestartInSameUtcDay()
    {
        var clock = new FakeClock(new DateTimeOffset(2026, 12, 30, 8, 0, 0, TimeSpan.Zero));
        var runStore = new FakeRunControlStore();
        runStore.SeedAdmission(new AdmissionRecord(new AdmissionKey(new DateOnly(2026, 12, 30)), "drive", "existing-item", Guid.NewGuid(), clock.UtcNow));

        var graph = new FakeSharePointGraphClient();
        graph.EnqueuePage(new DriveItemPage(
        [
            new GraphDriveItem("new-item", "orders.csv", 100, clock.UtcNow, "etag-1", "incoming", true)
        ], null));

        var worker = CreateWorker(clock, graph, runStore, new RecordingFileFailureSink(), new RecordingValidatedRowSink(), new RecordingUpsRequestGate());

        await worker.ExecuteOnceAsync(CancellationToken.None);

        runStore.AdmissionCreateAttempts.Should().Be(0);
    }

    [Fact]
    public async Task EmitsFileFailureAndZeroUpsCallsForOversizedInput()
    {
        var clock = new FakeClock(new DateTimeOffset(2026, 12, 30, 8, 0, 0, TimeSpan.Zero));
        var runStore = new FakeRunControlStore();
        var failures = new RecordingFileFailureSink();
        var rows = new RecordingValidatedRowSink();
        var upsGate = new RecordingUpsRequestGate();
        var graph = new FakeSharePointGraphClient();
        var selected = new GraphDriveItem("item-1", "orders.csv", 10, clock.UtcNow, "etag-1", "incoming", true);

        graph.EnqueuePage(new DriveItemPage([selected], null));
        graph.CurrentItem = selected;
        graph.DownloadedContent = new DownloadedContent(new MemoryStream(new byte[32]), "etag-1");

        var worker = CreateWorker(clock, graph, runStore, failures, rows, upsGate, maxInputBytes: 8);

        await worker.ExecuteOnceAsync(CancellationToken.None);

        failures.Failures.Should().ContainSingle();
        failures.Failures[0].Code.Should().Be("InputTooLarge");
        upsGate.NoCallCount.Should().Be(1);
        rows.Rows.Should().BeEmpty();
    }

    [Fact]
    public async Task EmitsFileFailureAndZeroUpsCallsForMalformedCsv()
    {
        var clock = new FakeClock(new DateTimeOffset(2026, 12, 30, 8, 0, 0, TimeSpan.Zero));
        var runStore = new FakeRunControlStore();
        var failures = new RecordingFileFailureSink();
        var rows = new RecordingValidatedRowSink();
        var upsGate = new RecordingUpsRequestGate();
        var graph = new FakeSharePointGraphClient();
        var selected = new GraphDriveItem("item-1", "orders.csv", 10, clock.UtcNow, "etag-1", "incoming", true);
        var csv = "SalesId,CustAccount,DeliveryAddressStreet,DeliveryAddressStreet,DeliveryAddressState,DeliveryAddressZipcode,DeliveryAddressCountry,ShipmentDate\n"
            + "100,ACCT,1 Main,1 Main,NY,00501,US,2026-12-30\n";

        graph.EnqueuePage(new DriveItemPage([selected], null));
        graph.CurrentItem = selected;
        graph.DownloadedContent = new DownloadedContent(new MemoryStream(Encoding.UTF8.GetBytes(csv)), "etag-1");

        var worker = CreateWorker(clock, graph, runStore, failures, rows, upsGate);

        await worker.ExecuteOnceAsync(CancellationToken.None);

        failures.Failures.Should().ContainSingle();
        failures.Failures[0].Code.Should().Be("DuplicateHeader");
        upsGate.NoCallCount.Should().Be(1);
        rows.Rows.Should().BeEmpty();
    }

    private static ShippingBatchWorker CreateWorker(
        FakeClock clock,
        FakeSharePointGraphClient graph,
        FakeRunControlStore runStore,
        RecordingFileFailureSink failureSink,
        RecordingValidatedRowSink rowSink,
        RecordingUpsRequestGate upsGate,
        long maxInputBytes = 1024)
    {
        var options = FrameworkOptions.Create(new ShippingOptions
        {
            Graph = new ShippingGraphOptions
            {
                SiteId = "site",
                DriveId = "drive",
                IncomingFolderId = "incoming",
                ProcessingFolderId = "processing",
                ProcessedFolderId = "processed",
                FailedFolderId = "failed",
                ResultsFolderId = "results",
                ControlLocation = "control"
            },
            Batch = new ShippingBatchOptions
            {
                MaxInputBytes = maxInputBytes,
                MaxRows = 5000,
                ConfigFreshnessMinutes = 30
            },
            Polling = new ShippingPollingOptions
            {
                Interval = TimeSpan.FromMinutes(15)
            }
        });

        return new ShippingBatchWorker(
            NullLogger<ShippingBatchWorker>.Instance,
            options,
            new NoOpConfigurationRefresherProvider(),
            clock,
            new OutstandingRunReconciler(runStore, NullLogger<OutstandingRunReconciler>.Instance),
            new IncomingFileSelector(graph),
            runStore,
            new ClaimCoordinator(graph, runStore, options),
            graph,
            new PreauthenticatedContentClient(),
            new CsvOrderParser(new AddressNormalizer()),
            rowSink,
            failureSink,
            upsGate);
    }
}