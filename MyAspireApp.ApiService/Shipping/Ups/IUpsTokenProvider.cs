namespace MyAspireApp.ApiService.Shipping.Ups;

public interface IUpsTokenProvider
{
    Task<string> GetAccessTokenAsync(CancellationToken cancellationToken);
    Task InvalidateAsync(CancellationToken cancellationToken);
}