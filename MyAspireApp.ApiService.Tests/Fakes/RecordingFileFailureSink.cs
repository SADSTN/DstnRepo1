using MyAspireApp.ApiService.Shipping.Contracts;

namespace MyAspireApp.ApiService.Tests.Fakes;

internal sealed class RecordingFileFailureSink : IFileFailureSink
{
    public List<FileValidationFailure> Failures { get; } = [];

    public Task PersistAsync(Guid runId, FileValidationFailure failure, CancellationToken cancellationToken)
    {
        Failures.Add(failure);
        return Task.CompletedTask;
    }
}