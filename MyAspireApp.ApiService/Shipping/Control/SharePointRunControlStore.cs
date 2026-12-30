using System.Collections.Concurrent;

namespace MyAspireApp.ApiService.Shipping.Control;

public sealed class SharePointRunControlStore : IRunControlStore
{
    private readonly ConcurrentDictionary<AdmissionKey, AdmissionRecord> _admissions = new();
    private readonly ConcurrentDictionary<Guid, RunManifest> _runs = new();

    public Task<AdmissionRecord?> GetAdmissionAsync(AdmissionKey key, CancellationToken cancellationToken)
    {
        _admissions.TryGetValue(key, out var record);
        return Task.FromResult(record);
    }

    public Task<bool> TryCreateAdmissionAsync(AdmissionRecord record, CancellationToken cancellationToken)
        => Task.FromResult(_admissions.TryAdd(record.Key, record));

    public Task<IReadOnlyList<RunManifest>> GetOutstandingRunsAsync(CancellationToken cancellationToken)
        => Task.FromResult<IReadOnlyList<RunManifest>>(_runs.Values.Where(static run => run.State is not RunState.SourceRouted and not RunState.Failed and not RunState.Superseded).ToList());

    public Task UpsertRunManifestAsync(RunManifest manifest, CancellationToken cancellationToken)
    {
        _runs[manifest.RunId] = manifest;
        return Task.CompletedTask;
    }
}