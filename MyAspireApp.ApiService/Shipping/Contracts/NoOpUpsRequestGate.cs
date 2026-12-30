namespace MyAspireApp.ApiService.Shipping.Contracts;

public sealed class NoOpUpsRequestGate : IUpsRequestGate
{
    public Task RecordNoCallAsync(Guid runId, CancellationToken cancellationToken) => Task.CompletedTask;
}