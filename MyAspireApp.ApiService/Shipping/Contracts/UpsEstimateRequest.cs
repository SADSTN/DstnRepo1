namespace MyAspireApp.ApiService.Shipping.Contracts;

public sealed record UpsEstimateRequest(
    Guid RunId,
    ShippingOrderInput ShippingOrderInput,
    NormalizedDestination NormalizedDestination);