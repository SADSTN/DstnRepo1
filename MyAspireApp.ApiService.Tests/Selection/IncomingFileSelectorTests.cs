using FluentAssertions;
using MyAspireApp.ApiService.Shipping.Graph;
using MyAspireApp.ApiService.Shipping.Ingestion;
using MyAspireApp.ApiService.Tests.Fakes;
using Xunit;

namespace MyAspireApp.ApiService.Tests.Selection;

public sealed class IncomingFileSelectorTests
{
    [Fact]
    public async Task SelectsOldestCsvAcrossMultiplePages()
    {
        var graph = new FakeSharePointGraphClient();
        graph.EnqueuePage(new DriveItemPage(
        [
            new GraphDriveItem("2", "latest.csv", 100, new DateTimeOffset(2026, 12, 30, 3, 0, 0, TimeSpan.Zero), "etag-2", "incoming", true)
        ], "page-2"));
        graph.EnqueuePage(new DriveItemPage(
        [
            new GraphDriveItem("1", "oldest.csv", 100, new DateTimeOffset(2026, 12, 29, 3, 0, 0, TimeSpan.Zero), "etag-1", "incoming", true)
        ], null));

        var selector = new IncomingFileSelector(graph);

        var selected = await selector.SelectOldestEligibleAsync(CancellationToken.None);

        selected.Should().NotBeNull();
        selected!.Id.Should().Be("1");
    }

    [Fact]
    public async Task BreaksTiesByItemId()
    {
        var created = new DateTimeOffset(2026, 12, 30, 3, 0, 0, TimeSpan.Zero);
        var graph = new FakeSharePointGraphClient();
        graph.EnqueuePage(new DriveItemPage(
        [
            new GraphDriveItem("b", "b.csv", 100, created, "etag-b", "incoming", true),
            new GraphDriveItem("a", "a.csv", 100, created, "etag-a", "incoming", true)
        ], null));

        var selector = new IncomingFileSelector(graph);

        var selected = await selector.SelectOldestEligibleAsync(CancellationToken.None);

        selected.Should().NotBeNull();
        selected!.Id.Should().Be("a");
    }
}