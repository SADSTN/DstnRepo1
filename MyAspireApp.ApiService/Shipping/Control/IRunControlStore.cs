namespace MyAspireApp.ApiService.Shipping.Control;

public interface IRunControlStore
{
    Task<AdmissionRecord?> GetAdmissionAsync(AdmissionKey key, CancellationToken cancellationToken);
    Task<bool> TryCreateAdmissionAsync(AdmissionRecord record, CancellationToken cancellationToken);
    Task<IReadOnlyList<RunManifest>> GetOutstandingRunsAsync(CancellationToken cancellationToken);
    Task UpsertRunManifestAsync(RunManifest manifest, CancellationToken cancellationToken);
}