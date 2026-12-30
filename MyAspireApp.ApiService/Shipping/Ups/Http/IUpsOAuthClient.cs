namespace MyAspireApp.ApiService.Shipping.Ups.Http;

public interface IUpsOAuthClient
{
    Task<UpsOAuthToken> RequestTokenAsync(CancellationToken cancellationToken);
}