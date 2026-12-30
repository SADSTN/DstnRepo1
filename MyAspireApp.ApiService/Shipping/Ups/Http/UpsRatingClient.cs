using System.Globalization;
using System.Net.Http.Headers;
using MyAspireApp.ApiService.Shipping.Configuration;
using MyAspireApp.ApiService.Shipping.Contracts;
using Microsoft.Extensions.Options;

namespace MyAspireApp.ApiService.Shipping.Ups.Http;

public sealed class UpsRatingClient(HttpClient httpClient, IOptions<ShippingOptions> options) : IUpsRatingClient
{
    public async Task<UpsRatingQuote> GetRateAsync(string accessToken, UpsEstimateRequest request, CancellationToken cancellationToken)
    {
        using var message = new HttpRequestMessage(HttpMethod.Post, options.Value.UPS.RatingPath)
        {
            Content = JsonContent.Create(new
            {
                RateRequest = new
                {
                    Shipment = new
                    {
                        Shipper = new { ShipperNumber = options.Value.UPS.AccountNumber },
                        ShipFrom = new
                        {
                            Address = new
                            {
                                AddressLine = new[] { options.Value.UPS.Origin.Street },
                                City = options.Value.UPS.Origin.City,
                                StateProvinceCode = options.Value.UPS.Origin.StateOrProvince,
                                PostalCode = options.Value.UPS.Origin.PostalCode,
                                CountryCode = options.Value.UPS.Origin.CountryCode
                            }
                        },
                        ShipTo = new
                        {
                            Address = new
                            {
                                AddressLine = new[] { request.NormalizedDestination.Street },
                                City = request.NormalizedDestination.City,
                                StateProvinceCode = request.NormalizedDestination.StateOrProvince,
                                PostalCode = request.NormalizedDestination.PostalCode,
                                CountryCode = request.NormalizedDestination.CountryCode
                            }
                        },
                        Service = new { Code = options.Value.UPS.ServiceCode },
                        Package = new
                        {
                            PackagingType = new { Code = options.Value.UPS.Package.PackagingType },
                            Dimensions = new
                            {
                                UnitOfMeasurement = new { Code = options.Value.UPS.Package.DimensionUnit },
                                Length = options.Value.UPS.Package.Length,
                                Width = options.Value.UPS.Package.Width,
                                Height = options.Value.UPS.Package.Height
                            },
                            PackageWeight = new
                            {
                                UnitOfMeasurement = new { Code = options.Value.UPS.Package.WeightUnit },
                                Weight = options.Value.UPS.Package.Weight
                            }
                        }
                    }
                }
            })
        };

        message.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        using var response = await httpClient.SendAsync(message, cancellationToken);

        if (!response.IsSuccessStatusCode)
        {
            throw new UpsOperationException(
                "RatingFailed",
                $"UPS rating failed with status {(int)response.StatusCode}.",
                UpsRetryClassifier.IsRetryable(response.StatusCode),
                response.StatusCode,
                UpsRetryClassifier.ParseRetryAfter(response));
        }

        var payload = await response.Content.ReadFromJsonAsync<UpsRatingResponse>(cancellationToken: cancellationToken)
            ?? throw new UpsOperationException("RatingInvalid", "UPS rating response was empty.", retryable: false);

        if (!string.Equals(payload.RateResponse?.Response?.ResponseStatus, "1", StringComparison.OrdinalIgnoreCase))
        {
            throw new UpsOperationException("RatingInvalid", "UPS rating response status was invalid.", retryable: false);
        }

        var ratedShipments = payload.RateResponse?.RatedShipment;
        var ratedShipment = ratedShipments?.FirstOrDefault(static x => x.Service?.Code is not null)
            ?? throw new UpsOperationException("RatingInvalid", "UPS rating did not include a rated shipment.", retryable: false);

        var totalCharge = string.Equals(options.Value.UPS.RateMode, "Negotiated", StringComparison.OrdinalIgnoreCase)
            ? ratedShipment.NegotiatedRateCharges?.TotalCharge
            : ratedShipment.TotalCharges;

        if (totalCharge is null
            || !decimal.TryParse(totalCharge.MonetaryValue, NumberStyles.Number, CultureInfo.InvariantCulture, out var amount)
            || string.IsNullOrWhiteSpace(totalCharge.CurrencyCode)
            || string.IsNullOrWhiteSpace(ratedShipment.Service?.Code))
        {
            throw new UpsOperationException("RatingInvalid", "UPS rating total charges were invalid.", retryable: false);
        }

        return new UpsRatingQuote(ratedShipment.Service.Code!, amount, totalCharge.CurrencyCode!);
    }
}