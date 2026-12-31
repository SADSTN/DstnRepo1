using System.Net;
using FluentAssertions;
using Microsoft.Extensions.Options;
using FrameworkOptions = Microsoft.Extensions.Options.Options;
using Moq;
using MyAspireApp.ApiService.Shipping.Configuration;
using MyAspireApp.ApiService.Shipping.Contracts;
using MyAspireApp.ApiService.Shipping.Ups;
using MyAspireApp.ApiService.Shipping.Ups.Http;
using Xunit;

namespace MyAspireApp.ApiService.Tests.Shipping.Ups;

public sealed class UpsQuoteServiceRetryTests
{
    [Fact]
    public async Task RetriesTransient429AndEventuallySucceeds()
    {
        var tokenProvider = CreateTokenProvider();
        var ratingClient = new Mock<IUpsRatingClient>();
        var transitClient = new Mock<IUpsTransitClient>();
        var request = CreateRequest();
        var attempts = 0;

        ratingClient
            .Setup(x => x.GetRateAsync(It.IsAny<string>(), It.IsAny<UpsEstimateRequest>(), It.IsAny<CancellationToken>()))
            .Returns(() =>
            {
                attempts++;
                if (attempts == 1)
                {
                    throw new UpsOperationException("RatingFailed", "throttle", true, (HttpStatusCode)429, TimeSpan.Zero);
                }

                return Task.FromResult(new UpsRatingQuote("03", 15m, "USD"));
            });

        transitClient
            .Setup(x => x.GetTransitAsync(It.IsAny<string>(), It.IsAny<UpsEstimateRequest>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new UpsTransitQuote("03", new DateOnly(2027, 1, 3)));

        var service = CreateService(tokenProvider.Object, ratingClient.Object, transitClient.Object, maxAttempts: 3);

        var quote = await service.GetQuoteAsync(request, CancellationToken.None);

        quote.Amount.Should().Be(15m);
        attempts.Should().Be(2);
    }

    [Fact]
    public async Task ReturnsBoundedFailureAfterRetryBudgetExhausted()
    {
        var tokenProvider = CreateTokenProvider();
        var ratingClient = new Mock<IUpsRatingClient>();
        var transitClient = new Mock<IUpsTransitClient>();
        ratingClient
            .Setup(x => x.GetRateAsync(It.IsAny<string>(), It.IsAny<UpsEstimateRequest>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new UpsOperationException("RatingFailed", "server", true, HttpStatusCode.ServiceUnavailable, TimeSpan.Zero));

        var service = CreateService(tokenProvider.Object, ratingClient.Object, transitClient.Object, maxAttempts: 3);

        var act = () => service.GetQuoteAsync(CreateRequest(), CancellationToken.None);

        await act.Should().ThrowAsync<UpsOperationException>();
        ratingClient.Verify(x => x.GetRateAsync(It.IsAny<string>(), It.IsAny<UpsEstimateRequest>(), It.IsAny<CancellationToken>()), Times.Exactly(3));
    }

    [Fact]
    public async Task DoesNotRetryNonRetryable4xx()
    {
        var tokenProvider = CreateTokenProvider();
        var ratingClient = new Mock<IUpsRatingClient>();
        var transitClient = new Mock<IUpsTransitClient>();
        ratingClient
            .Setup(x => x.GetRateAsync(It.IsAny<string>(), It.IsAny<UpsEstimateRequest>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new UpsOperationException("RatingInvalid", "bad request", false, HttpStatusCode.BadRequest));

        var service = CreateService(tokenProvider.Object, ratingClient.Object, transitClient.Object, maxAttempts: 3);

        var act = () => service.GetQuoteAsync(CreateRequest(), CancellationToken.None);

        await act.Should().ThrowAsync<UpsOperationException>();
        ratingClient.Verify(x => x.GetRateAsync(It.IsAny<string>(), It.IsAny<UpsEstimateRequest>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task RefreshesTokenOnSingleUnauthorizedThenSucceeds()
    {
        var tokenProvider = new Mock<IUpsTokenProvider>();
        tokenProvider.SetupSequence(x => x.GetAccessTokenAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync("token-1")
            .ReturnsAsync("token-2");

        var ratingClient = new Mock<IUpsRatingClient>();
        var transitClient = new Mock<IUpsTransitClient>();
        var attempts = 0;

        ratingClient.Setup(x => x.GetRateAsync(It.IsAny<string>(), It.IsAny<UpsEstimateRequest>(), It.IsAny<CancellationToken>()))
            .Returns(() =>
            {
                attempts++;
                if (attempts == 1)
                {
                    throw new UpsOperationException("Unauthorized", "401", false, HttpStatusCode.Unauthorized);
                }

                return Task.FromResult(new UpsRatingQuote("03", 22m, "USD"));
            });

        transitClient.Setup(x => x.GetTransitAsync(It.IsAny<string>(), It.IsAny<UpsEstimateRequest>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new UpsTransitQuote("03", new DateOnly(2027, 1, 4)));

        var service = CreateService(tokenProvider.Object, ratingClient.Object, transitClient.Object, maxAttempts: 3);

        var quote = await service.GetQuoteAsync(CreateRequest(), CancellationToken.None);

        quote.Amount.Should().Be(22m);
        tokenProvider.Verify(x => x.InvalidateAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    private static Mock<IUpsTokenProvider> CreateTokenProvider()
    {
        var mock = new Mock<IUpsTokenProvider>();
        mock.Setup(x => x.GetAccessTokenAsync(It.IsAny<CancellationToken>())).ReturnsAsync("token");
        mock.Setup(x => x.InvalidateAsync(It.IsAny<CancellationToken>())).Returns(Task.CompletedTask);
        return mock;
    }

    private static UpsQuoteService CreateService(IUpsTokenProvider tokenProvider, IUpsRatingClient ratingClient, IUpsTransitClient transitClient, int maxAttempts)
    {
        var options = FrameworkOptions.Create(new ShippingOptions
        {
            Retry = new ShippingRetryOptions
            {
                MaxAttempts = maxAttempts,
                BaseDelay = TimeSpan.Zero,
                MaxDelay = TimeSpan.FromSeconds(1)
            }
        });

        return new UpsQuoteService(tokenProvider, ratingClient, transitClient, options);
    }

    private static UpsEstimateRequest CreateRequest() =>
        new(Guid.NewGuid(), new ShippingOrderInput("S1", "C1", "1 Main", "New York", "NY", "00501", "US", new DateOnly(2026, 12, 30), 1), new NormalizedDestination("1 MAIN", "NEW YORK", "NY", "00501", "US"));
}