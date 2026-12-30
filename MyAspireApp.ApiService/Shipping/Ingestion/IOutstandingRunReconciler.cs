namespace MyAspireApp.ApiService.Shipping.Ingestion;

public interface IOutstandingRunReconciler
{
    Task ReconcileAsync(CancellationToken cancellationToken);
}