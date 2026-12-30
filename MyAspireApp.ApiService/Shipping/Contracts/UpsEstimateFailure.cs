namespace MyAspireApp.ApiService.Shipping.Contracts;

public sealed record UpsEstimateFailure(
    string Code,
    string Message,
    bool Retryable);