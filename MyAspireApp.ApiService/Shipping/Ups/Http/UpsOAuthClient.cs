using System.Net.Http.Headers;
using System.Text;
using Microsoft.Extensions.Options;
using MyAspireApp.ApiService.Shipping.Configuration;

namespace MyAspireApp.ApiService.Shipping.Ups.Http;

public sealed class UpsOAuthClient(HttpClient httpClient, IOptions<ShippingOptions> options) : IUpsOAuthClient
{
    public async Task<UpsOAuthToken> RequestTokenAsync(CancellationToken cancellationToken)
    {
        var upsOptions = options.Value.UPS;
        using var request = new HttpRequestMessage(HttpMethod.Post, upsOptions.OAuthTokenPath)
        {
            Content = new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["grant_type"] = "client_credentials"
            })
        };

        var credentialBytes = Encoding.UTF8.GetBytes($"{upsOptions.OAuthClientId}:{upsOptions.OAuthClientSecret}");
        request.Headers.Authorization = new AuthenticationHeaderValue("Basic", Convert.ToBase64String(credentialBytes));

        if (!string.IsNullOrWhiteSpace(upsOptions.MerchantId))
        {
            request.Headers.TryAddWithoutValidation("x-merchant-id", upsOptions.MerchantId);
        }

        using var response = await httpClient.SendAsync(request, cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            throw new UpsOperationException(
                "OAuthFailed",
                $"UPS OAuth failed with status {(int)response.StatusCode}.",
                UpsRetryClassifier.IsRetryable(response.StatusCode),
                response.StatusCode,
                UpsRetryClassifier.ParseRetryAfter(response));
        }

        var payload = await response.Content.ReadFromJsonAsync<UpsOAuthResponse>(cancellationToken: cancellationToken)
            ?? throw new UpsOperationException("OAuthInvalid", "UPS OAuth response was empty.", retryable: false);

        if (string.IsNullOrWhiteSpace(payload.AccessToken)
            || !string.Equals(payload.TokenType, "bearer", StringComparison.OrdinalIgnoreCase)
            || !int.TryParse(payload.ExpiresIn, out var expiresIn)
            || expiresIn <= 0)
        {
            throw new UpsOperationException("OAuthInvalid", "UPS OAuth response was invalid.", retryable: false);
        }

        return new UpsOAuthToken(payload.AccessToken, payload.TokenType, expiresIn);
    }
}