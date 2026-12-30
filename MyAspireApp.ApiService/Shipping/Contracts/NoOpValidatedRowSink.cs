namespace MyAspireApp.ApiService.Shipping.Contracts;

public sealed class NoOpValidatedRowSink : IValidatedRowSink
{
    public Task PersistAsync(Guid runId, IReadOnlyList<ValidatedShippingRow> rows, CancellationToken cancellationToken) => Task.CompletedTask;
}