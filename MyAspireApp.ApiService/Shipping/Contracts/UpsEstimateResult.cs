namespace MyAspireApp.ApiService.Shipping.Contracts;

public sealed record UpsEstimateResult(
    Guid RunId,
    int SourceRowOrdinal,
    IReadOnlyDictionary<string, string> OriginalFields,
    UpsEstimateSuccess? Success,
    UpsEstimateFailure? Failure)
{
    public bool IsSuccess => Success is not null;
}