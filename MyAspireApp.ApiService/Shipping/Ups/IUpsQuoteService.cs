using MyAspireApp.ApiService.Shipping.Contracts;

namespace MyAspireApp.ApiService.Shipping.Ups;

public interface IUpsQuoteService
{
    Task<UpsQuote> GetQuoteAsync(UpsEstimateRequest request, CancellationToken cancellationToken);
}