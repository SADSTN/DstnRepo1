namespace MyAspireApp.ApiService.Shipping.Contracts;

public interface IValidatedRowSink
{
    Task PersistAsync(Guid runId, IReadOnlyList<ValidatedShippingRow> rows, CancellationToken cancellationToken);
}