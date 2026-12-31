using MyAspireApp.ApiService.Shipping.Control;

namespace MyAspireApp.ApiService.Tests.Fakes;

internal sealed class FakeRunControlStore : IRunControlStore
{
    private readonly Dictionary<AdmissionKey, AdmissionRecord> _admissions = new();
    private readonly Dictionary<Guid, RunManifest> _runs = new();

    public int AdmissionCreateAttempts { get; private set; }

    public Task<AdmissionRecord?> GetAdmissionAsync(AdmissionKey key, CancellationToken cancellationToken)
    {
        _admissions.TryGetValue(key, out var value);
        return Task.FromResult(value);
    }

    public Task<bool> TryCreateAdmissionAsync(AdmissionRecord record, CancellationToken cancellationToken)
    {
        AdmissionCreateAttempts++;
        if (_admissions.ContainsKey(record.Key))
        {
            return Task.FromResult(false);
        }

        _admissions[record.Key] = record;
        return Task.FromResult(true);
    }

    public Task<IReadOnlyList<RunManifest>> GetOutstandingRunsAsync(CancellationToken cancellationToken)
        => Task.FromResult<IReadOnlyList<RunManifest>>(_runs.Values.ToList());

    public Task UpsertRunManifestAsync(RunManifest manifest, CancellationToken cancellationToken)
    {
        _runs[manifest.RunId] = manifest;
        return Task.CompletedTask;
    }

    public void SeedAdmission(AdmissionRecord record) => _admissions[record.Key] = record;

    public IReadOnlyList<RunManifest> RunManifests => _runs.Values.ToList();
}