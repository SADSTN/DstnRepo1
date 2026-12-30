namespace MyAspireApp.ApiService.Shipping.Contracts;

public sealed record UpsEstimateSuccess(
    decimal Amount,
    string CurrencyCode,
    DateOnly DeliveryDate,
    bool FromCache);