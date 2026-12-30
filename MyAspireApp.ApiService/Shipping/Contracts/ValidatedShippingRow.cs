namespace MyAspireApp.ApiService.Shipping.Contracts;

public sealed record ValidatedShippingRow(
    ShippingOrderInput ShippingOrderInput,
    NormalizedDestination? NormalizedDestination,
    IReadOnlyList<RowValidationIssue> Issues,
    IReadOnlyDictionary<string, string> OriginalFields)
{
    public bool IsValid => Issues.Count == 0 && NormalizedDestination is not null;
}