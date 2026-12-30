using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;
using MyAspireApp.ApiService.Shipping.Configuration;

namespace MyAspireApp.ApiService.Shipping.Ups;

public sealed class UpsEstimateCache(
    IMemoryCache memoryCache,
    UpsEstimateCacheKeyFactory keyFactory,
    IOptions<ShippingOptions> options) : IUpsEstimateCache
{
    public bool TryGet(Contracts.UpsEstimateRequest request, out UpsQuote? quote)
    {
        var key = keyFactory.Create(request, options.Value.UPS);
        if (memoryCache.TryGetValue(key, out UpsQuote? cached) && cached is not null)
        {
            quote = cached;
            return true;
        }

        quote = null;
        return false;
    }

    public void Set(Contracts.UpsEstimateRequest request, UpsQuote quote)
    {
        var key = keyFactory.Create(request, options.Value.UPS);
        memoryCache.Set(key, quote, new MemoryCacheEntryOptions
        {
            AbsoluteExpirationRelativeToNow = options.Value.Cache.Ttl
        });
    }
}