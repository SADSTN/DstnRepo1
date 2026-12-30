using MyAspireApp.ApiService.Shipping.Contracts;

namespace MyAspireApp.ApiService.Tests.Fakes;

internal sealed class RecordingValidatedRowSink : IValidatedRowSink
{
    public List<ValidatedShippingRow> Rows { get; } = [];

    public Task PersistAsync(Guid runId, IReadOnlyList<ValidatedShippingRow> rows, CancellationToken cancellationToken)
    {
        Rows.AddRange(rows);
        return Task.CompletedTask;
    }
}