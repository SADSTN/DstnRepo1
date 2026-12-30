namespace MyAspireApp.ApiService.Shipping.Contracts;

public interface IUpsRequestGate
{
    Task RecordNoCallAsync(Guid runId, CancellationToken cancellationToken);
}