using MyAspireApp.ApiService.Shipping.Contracts;

namespace MyAspireApp.ApiService.Tests.Fakes;

internal sealed class RecordingUpsEstimateResultSink : IUpsEstimateResultSink
{
    public List<UpsEstimateResult> Results { get; } = [];

    public Task PersistAsync(Guid runId, IReadOnlyList<UpsEstimateResult> results, CancellationToken cancellationToken)
    {
        Results.AddRange(results);
        return Task.CompletedTask;
    }
}