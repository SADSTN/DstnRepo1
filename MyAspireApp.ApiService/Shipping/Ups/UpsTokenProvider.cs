using MyAspireApp.ApiService.Shipping.Ups.Http;

namespace MyAspireApp.ApiService.Shipping.Ups;

public sealed class UpsTokenProvider(IUpsOAuthClient oauthClient) : IUpsTokenProvider
{
    private readonly SemaphoreSlim _gate = new(1, 1);
    private UpsOAuthToken? _token;
    private DateTimeOffset _expiresAtUtc;

    public async Task<string> GetAccessTokenAsync(CancellationToken cancellationToken)
    {
        if (HasValidToken())
        {
            return _token!.AccessToken;
        }

        await _gate.WaitAsync(cancellationToken);
        try
        {
            if (HasValidToken())
            {
                return _token!.AccessToken;
            }

            var token = await oauthClient.RequestTokenAsync(cancellationToken);
            _token = token;
            _expiresAtUtc = DateTimeOffset.UtcNow.AddSeconds(Math.Max(1, token.ExpiresInSeconds - 60));
            return token.AccessToken;
        }
        finally
        {
            _gate.Release();
        }
    }

    public Task InvalidateAsync(CancellationToken cancellationToken)
    {
        _token = null;
        _expiresAtUtc = default;
        return Task.CompletedTask;
    }

    private bool HasValidToken() =>
        _token is not null
        && !string.IsNullOrWhiteSpace(_token.AccessToken)
        && _expiresAtUtc > DateTimeOffset.UtcNow;
}