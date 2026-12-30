using MyAspireApp.ApiService.Shipping.Contracts;

namespace MyAspireApp.ApiService.Shipping.Ups.Http;

public interface IUpsTransitClient
{
    Task<UpsTransitQuote> GetTransitAsync(string accessToken, UpsEstimateRequest request, CancellationToken cancellationToken);
}