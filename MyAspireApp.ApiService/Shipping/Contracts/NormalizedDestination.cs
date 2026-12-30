namespace MyAspireApp.ApiService.Shipping.Contracts;

public sealed record NormalizedDestination(
    string Street,
    string City,
    string StateOrProvince,
    string PostalCode,
    string CountryCode);