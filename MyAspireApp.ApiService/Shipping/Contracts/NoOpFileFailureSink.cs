namespace MyAspireApp.ApiService.Shipping.Contracts;

public sealed class NoOpFileFailureSink : IFileFailureSink
{
    public Task PersistAsync(Guid runId, FileValidationFailure failure, CancellationToken cancellationToken) => Task.CompletedTask;
}