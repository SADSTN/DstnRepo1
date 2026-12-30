using System.Globalization;
using MyAspireApp.ApiService.Shipping.Configuration;
using MyAspireApp.ApiService.Shipping.Contracts;
using MyAspireApp.ApiService.Shipping.Hosting;

namespace MyAspireApp.ApiService.Shipping.Ups;

public sealed class UpsEstimateCacheKeyFactory(ISystemClock clock)
{
    public string Create(UpsEstimateRequest request, ShippingUpsOptions options)
    {
        var day = DateOnly.FromDateTime(clock.UtcNow.UtcDateTime);
        var package = options.Package;
        var origin = options.Origin;
        var destination = request.NormalizedDestination;

        return string.Join('|',
            "v1",
            day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            options.Environment,
            options.AccountNumber,
            request.ShippingOrderInput.ShipmentDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            origin.Street,
            origin.City,
            origin.StateOrProvince,
            origin.PostalCode,
            origin.CountryCode,
            destination.Street,
            destination.City,
            destination.StateOrProvince,
            destination.PostalCode,
            destination.CountryCode,
            options.ServiceCode,
            options.TransitServiceCode,
            options.RateMode,
            package.PackagingType,
            package.PackageCount.ToString(CultureInfo.InvariantCulture),
            package.Weight.ToString(CultureInfo.InvariantCulture),
            package.WeightUnit,
            package.Length.ToString(CultureInfo.InvariantCulture),
            package.Width.ToString(CultureInfo.InvariantCulture),
            package.Height.ToString(CultureInfo.InvariantCulture),
            package.DimensionUnit,
            package.ResidentialIndicator.ToString(CultureInfo.InvariantCulture));
    }
}