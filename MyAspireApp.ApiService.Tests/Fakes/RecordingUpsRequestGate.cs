using MyAspireApp.ApiService.Shipping.Contracts;

namespace MyAspireApp.ApiService.Tests.Fakes;

internal sealed class RecordingUpsRequestGate : IUpsRequestGate
{
    public int NoCallCount { get; private set; }

    public Task RecordNoCallAsync(Guid runId, CancellationToken cancellationToken)
    {
        NoCallCount++;
        return Task.CompletedTask;
    }
}