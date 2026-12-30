namespace MyAspireApp.ApiService.Shipping.Contracts;

public interface IFileFailureSink
{
    Task PersistAsync(Guid runId, FileValidationFailure failure, CancellationToken cancellationToken);
}