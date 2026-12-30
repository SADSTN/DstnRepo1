using MyAspireApp.ApiService.Shipping.Contracts;

namespace MyAspireApp.ApiService.Shipping.Ups;

public interface IUpsEstimateCache
{
    bool TryGet(UpsEstimateRequest request, out UpsQuote? quote);
    void Set(UpsEstimateRequest request, UpsQuote quote);
}