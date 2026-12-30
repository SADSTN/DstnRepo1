namespace MyAspireApp.ApiService.Shipping.Contracts;

public interface IUpsEstimateProcessor
{
    Task<IReadOnlyList<UpsEstimateResult>> ProcessAsync(Guid runId, IReadOnlyList<ValidatedShippingRow> rows, CancellationToken cancellationToken);
}