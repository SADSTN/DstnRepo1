using FluentAssertions;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;
using FrameworkOptions = Microsoft.Extensions.Options.Options;
using MyAspireApp.ApiService.Shipping.Configuration;
using MyAspireApp.ApiService.Shipping.Contracts;
using MyAspireApp.ApiService.Shipping.Ups;
using MyAspireApp.ApiService.Tests.Fakes;
using Xunit;

namespace MyAspireApp.ApiService.Tests.Shipping.Ups;

public sealed class UpsEstimateCacheTests
{
    [Fact]
    public void ReturnsHitForSameRequestOnSameUtcDay()
    {
        var clock = new FakeClock(new DateTimeOffset(2026, 12, 30, 8, 0, 0, TimeSpan.Zero));
        var cache = CreateCache(clock);
        var request = CreateRequest(postalCode: "00501");
        var quote = new UpsQuote(10m, "USD", new DateOnly(2027, 1, 2));

        cache.Set(request, quote);

        cache.TryGet(request, out var cached).Should().BeTrue();
        cached.Should().Be(quote);
    }

    [Fact]
    public void ReturnsMissForSameRequestOnNewUtcDay()
    {
        var clock = new FakeClock(new DateTimeOffset(2026, 12, 30, 8, 0, 0, TimeSpan.Zero));
        var cache = CreateCache(clock);
        var request = CreateRequest(postalCode: "00501");
        cache.Set(request, new UpsQuote(10m, "USD", new DateOnly(2027, 1, 2)));

        clock.UtcNow = new DateTimeOffset(2026, 12, 31, 8, 0, 0, TimeSpan.Zero);

        cache.TryGet(request, out _).Should().BeFalse();
    }

    [Fact]
    public void ReturnsMissForDifferentRequestAttributes()
    {
        var clock = new FakeClock(new DateTimeOffset(2026, 12, 30, 8, 0, 0, TimeSpan.Zero));
        var cache = CreateCache(clock);
        cache.Set(CreateRequest(postalCode: "00501"), new UpsQuote(10m, "USD", new DateOnly(2027, 1, 2)));

        cache.TryGet(CreateRequest(postalCode: "10001"), out _).Should().BeFalse();
    }

    private static UpsEstimateCache CreateCache(FakeClock clock)
    {
        var options = FrameworkOptions.Create(new ShippingOptions
        {
            Cache = new ShippingCacheOptions { Ttl = TimeSpan.FromHours(24) },
            UPS = new ShippingUpsOptions()
        });

        return new UpsEstimateCache(new MemoryCache(new MemoryCacheOptions()), new UpsEstimateCacheKeyFactory(clock), options);
    }

    private static UpsEstimateRequest CreateRequest(string postalCode) =>
        new(Guid.NewGuid(), new ShippingOrderInput("S1", "C1", "1 Main", "New York", "NY", postalCode, "US", new DateOnly(2026, 12, 30), 1), new NormalizedDestination("1 MAIN", "NEW YORK", "NY", postalCode, "US"));
}