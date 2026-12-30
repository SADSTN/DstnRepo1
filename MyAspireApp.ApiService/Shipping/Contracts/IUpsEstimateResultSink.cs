namespace MyAspireApp.ApiService.Shipping.Contracts;

public interface IUpsEstimateResultSink
{
    Task PersistAsync(Guid runId, IReadOnlyList<UpsEstimateResult> results, CancellationToken cancellationToken);
}