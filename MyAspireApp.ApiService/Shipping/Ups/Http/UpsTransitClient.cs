using System.Globalization;
using System.Net.Http.Headers;
using Microsoft.Extensions.Options;
using MyAspireApp.ApiService.Shipping.Configuration;
using MyAspireApp.ApiService.Shipping.Contracts;

namespace MyAspireApp.ApiService.Shipping.Ups.Http;

public sealed class UpsTransitClient(HttpClient httpClient, IOptions<ShippingOptions> options) : IUpsTransitClient
{
    public async Task<UpsTransitQuote> GetTransitAsync(string accessToken, UpsEstimateRequest request, CancellationToken cancellationToken)
    {
        using var message = new HttpRequestMessage(HttpMethod.Post, options.Value.UPS.TransitPath)
        {
            Content = JsonContent.Create(new
            {
                originCountryCode = options.Value.UPS.Origin.CountryCode,
                originStateProvince = options.Value.UPS.Origin.StateOrProvince,
                originCityName = options.Value.UPS.Origin.City,
                originPostalCode = options.Value.UPS.Origin.PostalCode,
                destinationCountryCode = request.NormalizedDestination.CountryCode,
                destinationStateProvince = request.NormalizedDestination.StateOrProvince,
                destinationCityName = request.NormalizedDestination.City,
                destinationPostalCode = request.NormalizedDestination.PostalCode,
                shipDate = request.ShippingOrderInput.ShipmentDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                weight = options.Value.UPS.Package.Weight,
                weightUnitOfMeasure = options.Value.UPS.Package.WeightUnit,
                packageCount = options.Value.UPS.Package.PackageCount,
                serviceCode = options.Value.UPS.TransitServiceCode,
                residentialIndicator = options.Value.UPS.Package.ResidentialIndicator
            })
        };

        message.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        message.Headers.TryAddWithoutValidation("transId", Guid.NewGuid().ToString("N"));
        message.Headers.TryAddWithoutValidation("transactionSrc", "MyAspireApp");

        using var response = await httpClient.SendAsync(message, cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            throw new UpsOperationException(
                "TransitFailed",
                $"UPS transit failed with status {(int)response.StatusCode}.",
                UpsRetryClassifier.IsRetryable(response.StatusCode),
                response.StatusCode,
                UpsRetryClassifier.ParseRetryAfter(response));
        }

        var payload = await response.Content.ReadFromJsonAsync<UpsTransitResponse>(cancellationToken: cancellationToken)
            ?? throw new UpsOperationException("TransitInvalid", "UPS transit response was empty.", retryable: false);

        var service = payload.EmsResponse?.Services.FirstOrDefault(static x => x.ServiceLevel is not null)
            ?? throw new UpsOperationException("TransitInvalid", "UPS transit did not include a matching service.", retryable: false);

        if (!DateOnly.TryParseExact(service.DeliveryDate, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var deliveryDate)
            || string.IsNullOrWhiteSpace(service.ServiceLevel))
        {
            throw new UpsOperationException("TransitInvalid", "UPS transit delivery date was invalid.", retryable: false);
        }

        return new UpsTransitQuote(service.ServiceLevel!, deliveryDate);
    }
}