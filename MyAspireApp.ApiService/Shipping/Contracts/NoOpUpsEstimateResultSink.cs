namespace MyAspireApp.ApiService.Shipping.Contracts;

public sealed class NoOpUpsEstimateResultSink : IUpsEstimateResultSink
{
    public Task PersistAsync(Guid runId, IReadOnlyList<UpsEstimateResult> results, CancellationToken cancellationToken) => Task.CompletedTask;
}