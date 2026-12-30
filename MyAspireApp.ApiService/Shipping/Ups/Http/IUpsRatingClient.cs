using MyAspireApp.ApiService.Shipping.Contracts;

namespace MyAspireApp.ApiService.Shipping.Ups.Http;

public interface IUpsRatingClient
{
    Task<UpsRatingQuote> GetRateAsync(string accessToken, UpsEstimateRequest request, CancellationToken cancellationToken);
}