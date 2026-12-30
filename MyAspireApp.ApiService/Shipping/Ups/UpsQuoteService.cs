using Microsoft.Extensions.Options;
using MyAspireApp.ApiService.Shipping.Configuration;
using MyAspireApp.ApiService.Shipping.Contracts;
using MyAspireApp.ApiService.Shipping.Ups.Http;

namespace MyAspireApp.ApiService.Shipping.Ups;

public sealed class UpsQuoteService(
    IUpsTokenProvider tokenProvider,
    IUpsRatingClient ratingClient,
    IUpsTransitClient transitClient,
    IOptions<ShippingOptions> options) : IUpsQuoteService
{
    public async Task<UpsQuote> GetQuoteAsync(UpsEstimateRequest request, CancellationToken cancellationToken)
    {
        UpsOperationException? unauthorized = null;
        UpsOperationException? lastRetryable = null;

        for (var attempt = 1; attempt <= Math.Max(1, options.Value.Retry.MaxAttempts); attempt++)
        {
            var accessToken = await tokenProvider.GetAccessTokenAsync(cancellationToken);
            try
            {
                var rating = await ratingClient.GetRateAsync(accessToken, request, cancellationToken);
                var transit = await transitClient.GetTransitAsync(accessToken, request, cancellationToken);

                if (!string.Equals(rating.ServiceCode, transit.ServiceCode, StringComparison.OrdinalIgnoreCase))
                {
                    throw new UpsOperationException("ServiceMismatch", "UPS rating and transit services did not match.", retryable: false);
                }

                return new UpsQuote(rating.Amount, rating.CurrencyCode, transit.DeliveryDate);
            }
            catch (UpsOperationException ex) when (ex.StatusCode == System.Net.HttpStatusCode.Unauthorized && unauthorized is null)
            {
                unauthorized = ex;
                await tokenProvider.InvalidateAsync(cancellationToken);
                continue;
            }

            catch (UpsOperationException ex) when (ex.Retryable && attempt < Math.Max(1, options.Value.Retry.MaxAttempts))
            {
                lastRetryable = ex;
                var delay = ex.RetryAfter ?? ComputeDelay(attempt);
                if (delay > options.Value.Retry.MaxDelay)
                {
                    throw new UpsOperationException(ex.Code, ex.Message, retryable: true, ex.StatusCode, delay, ex);
                }

                await Task.Delay(delay, cancellationToken);
                continue;
            }
            catch (UpsOperationException ex) when (ex.Retryable)
            {
                lastRetryable = ex;
                throw;
            }
        }

        throw unauthorized ?? lastRetryable ?? new UpsOperationException("QuoteFailed", "UPS quote failed after the configured retry budget was exhausted.", retryable: true);
    }

    private TimeSpan ComputeDelay(int attempt)
    {
        var baseMs = options.Value.Retry.BaseDelay.TotalMilliseconds;
        var multiplier = Math.Pow(2, Math.Max(0, attempt - 1));
        var computed = TimeSpan.FromMilliseconds(baseMs * multiplier);
        return computed <= options.Value.Retry.MaxDelay ? computed : options.Value.Retry.MaxDelay;
    }
}