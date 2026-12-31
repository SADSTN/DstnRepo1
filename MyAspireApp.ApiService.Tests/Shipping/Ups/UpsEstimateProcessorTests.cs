using FluentAssertions;
using Moq;
using MyAspireApp.ApiService.Shipping.Contracts;
using MyAspireApp.ApiService.Shipping.Ups;
using Xunit;

namespace MyAspireApp.ApiService.Tests.Shipping.Ups;

public sealed class UpsEstimateProcessorTests
{
    [Fact]
    public async Task MapsSuccessfulUpsEstimateAndPreservesRowIdentity()
    {
        var cache = new Mock<IUpsEstimateCache>();
        var quoteService = new Mock<IUpsQuoteService>();
        var processor = new UpsEstimateProcessor(cache.Object, quoteService.Object);
        var runId = Guid.NewGuid();
        var row = CreateValidRow(7);

        quoteService
            .Setup(x => x.GetQuoteAsync(It.IsAny<UpsEstimateRequest>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new UpsQuote(12.34m, "USD", new DateOnly(2027, 1, 2)));

        var results = await processor.ProcessAsync(runId, [row], CancellationToken.None);

        results.Should().ContainSingle();
        results[0].RunId.Should().Be(runId);
        results[0].SourceRowOrdinal.Should().Be(7);
        results[0].IsSuccess.Should().BeTrue();
        Assert.NotNull(results[0].Success);
        results[0].Success!.Amount.Should().Be(12.34m);
        results[0].Success!.CurrencyCode.Should().Be("USD");
        results[0].Success!.DeliveryDate.Should().Be(new DateOnly(2027, 1, 2));
        results[0].Success!.FromCache.Should().BeFalse();
    }

    [Fact]
    public async Task ReturnsFailureAndMakesZeroUpsCallsForMalformedRow()
    {
        var cache = new Mock<IUpsEstimateCache>(MockBehavior.Strict);
        var quoteService = new Mock<IUpsQuoteService>(MockBehavior.Strict);
        var processor = new UpsEstimateProcessor(cache.Object, quoteService.Object);
        var row = new ValidatedShippingRow(
            new ShippingOrderInput("S1", "C1", "street", "city", "NY", "00501", "US", new DateOnly(2026, 12, 30), 2),
            null,
            [new RowValidationIssue(2, "BadAddress", "Bad address")],
            new Dictionary<string, string>());

        var results = await processor.ProcessAsync(Guid.NewGuid(), [row], CancellationToken.None);

        results.Should().ContainSingle();
        results[0].Failure.Should().NotBeNull();
        quoteService.VerifyNoOtherCalls();
        cache.VerifyNoOtherCalls();
    }

    private static ValidatedShippingRow CreateValidRow(int ordinal, string postalCode = "00501") =>
        new(
            new ShippingOrderInput("S1", "C1", "1 Main St", "New York", "NY", postalCode, "US", new DateOnly(2026, 12, 30), ordinal),
            new NormalizedDestination("1 MAIN ST", "NEW YORK", "NY", postalCode, "US"),
            [],
            new Dictionary<string, string> { ["SalesId"] = "S1" });
}