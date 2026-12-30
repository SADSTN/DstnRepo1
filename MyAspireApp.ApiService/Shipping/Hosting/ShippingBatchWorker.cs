using Microsoft.Extensions.Configuration.AzureAppConfiguration;
using Microsoft.Extensions.Options;
using MyAspireApp.ApiService.Shipping.Configuration;
using MyAspireApp.ApiService.Shipping.Contracts;
using MyAspireApp.ApiService.Shipping.Control;
using MyAspireApp.ApiService.Shipping.Csv;
using MyAspireApp.ApiService.Shipping.Graph;
using MyAspireApp.ApiService.Shipping.Ingestion;

namespace MyAspireApp.ApiService.Shipping.Hosting;

public sealed class ShippingBatchWorker(
    ILogger<ShippingBatchWorker> logger,
    IOptions<ShippingOptions> shippingOptions,
    IConfigurationRefresherProvider refresherProvider,
    ISystemClock clock,
    IOutstandingRunReconciler reconciler,
    IIncomingFileSelector selector,
    IRunControlStore runControlStore,
    ClaimCoordinator claimCoordinator,
    ISharePointGraphClient graphClient,
    IPreauthenticatedContentClient preauthenticatedContentClient,
    ICsvOrderParser csvOrderParser,
    IValidatedRowSink validatedRowSink,
    IFileFailureSink fileFailureSink,
    IUpsRequestGate upsRequestGate) : BackgroundService
{
    private readonly ILogger<ShippingBatchWorker> _logger = logger;
    private readonly ShippingOptions _shippingOptions = shippingOptions.Value;
    private readonly IConfigurationRefresherProvider _refresherProvider = refresherProvider;
    private readonly ISystemClock _clock = clock;
    private readonly IOutstandingRunReconciler _reconciler = reconciler;
    private readonly IIncomingFileSelector _selector = selector;
    private readonly IRunControlStore _runControlStore = runControlStore;
    private readonly ClaimCoordinator _claimCoordinator = claimCoordinator;
    private readonly ISharePointGraphClient _graphClient = graphClient;
    private readonly IPreauthenticatedContentClient _preauthenticatedContentClient = preauthenticatedContentClient;
    private readonly ICsvOrderParser _csvOrderParser = csvOrderParser;
    private readonly IValidatedRowSink _validatedRowSink = validatedRowSink;
    private readonly IFileFailureSink _fileFailureSink = fileFailureSink;
    private readonly IUpsRequestGate _upsRequestGate = upsRequestGate;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            await ExecuteOnceAsync(stoppingToken);
            await Task.Delay(_shippingOptions.Polling.Interval, stoppingToken);
        }
    }

    public async Task ExecuteOnceAsync(CancellationToken cancellationToken)
    {
        if (!await RefreshConfigurationAsync(cancellationToken))
        {
            _logger.LogWarning("Skipping admission because configuration refresh did not establish freshness.");
            return;
        }

        if (_shippingOptions.Graph.HasPlaceholders())
        {
            _logger.LogWarning("Skipping admission because SharePoint configuration placeholders are still present.");
            return;
        }

        await _reconciler.ReconcileAsync(cancellationToken);

        var utcToday = DateOnly.FromDateTime(_clock.UtcNow.UtcDateTime);
        var admissionKey = new AdmissionKey(utcToday);
        var existingAdmission = await _runControlStore.GetAdmissionAsync(admissionKey, cancellationToken);
        if (existingAdmission is not null)
        {
            _logger.LogInformation("Admission for {UtcDate} already exists for item {ItemId}; no second admission will be created.", admissionKey, existingAdmission.SourceItemId);
            return;
        }

        var selected = await _selector.SelectOldestEligibleAsync(cancellationToken);
        if (selected is null)
        {
            _logger.LogInformation("No eligible CSV file found during poll.");
            return;
        }

        var runId = Guid.NewGuid();
        var admission = new AdmissionRecord(admissionKey, _shippingOptions.Graph.DriveId, selected.Id, runId, _clock.UtcNow);
        if (!await _runControlStore.TryCreateAdmissionAsync(admission, cancellationToken))
        {
            _logger.LogInformation("Admission was created concurrently for {UtcDate}; skipping new admission.", admissionKey);
            return;
        }

        var claimed = await _claimCoordinator.ClaimAsync(runId, selected, cancellationToken);
        var download = await _graphClient.DownloadAsync(_shippingOptions.Graph.DriveId, selected.Id, cancellationToken);

        DownloadedSource downloadedSource;
        try
        {
            downloadedSource = await _preauthenticatedContentClient.DownloadAsync(download.Content, download.ETag, _shippingOptions.Batch.MaxInputBytes, cancellationToken);
        }
        catch (InvalidDataException)
        {
            await _upsRequestGate.RecordNoCallAsync(runId, cancellationToken);
            await _fileFailureSink.PersistAsync(runId, new FileValidationFailure("InputTooLarge", "Input exceeded the configured byte limit.", selected.Id, selected.Name), cancellationToken);
            return;
        }

        var currentItem = await _graphClient.GetItemAsync(_shippingOptions.Graph.DriveId, selected.Id, cancellationToken);
        if (currentItem is null || !string.Equals(currentItem.ETag, claimed.ETag, StringComparison.Ordinal))
        {
            await _upsRequestGate.RecordNoCallAsync(runId, cancellationToken);
            await _fileFailureSink.PersistAsync(runId, new FileValidationFailure("SourceChanged", "Source changed after claim or download.", selected.Id, selected.Name), cancellationToken);
            return;
        }

        await _runControlStore.UpsertRunManifestAsync(new RunManifest(runId, _shippingOptions.Graph.DriveId, selected.Id, claimed.ETag, downloadedSource.Sha256, _clock.UtcNow, RunState.Processing, null, null, null, null, 0), cancellationToken);

        var parseResult = await _csvOrderParser.ParseAsync(downloadedSource.Bytes, selected.Id, selected.Name, utcToday, _shippingOptions.Batch.MaxRows, cancellationToken);
        if (parseResult.HasFileFailure)
        {
            await _upsRequestGate.RecordNoCallAsync(runId, cancellationToken);
            await _fileFailureSink.PersistAsync(runId, parseResult.FileFailure!, cancellationToken);
            return;
        }

        await _validatedRowSink.PersistAsync(runId, parseResult.Rows, cancellationToken);
    }

    private async Task<bool> RefreshConfigurationAsync(CancellationToken cancellationToken)
    {
        var refreshers = _refresherProvider.Refreshers.ToList();
        if (refreshers.Count == 0)
        {
            return true;
        }

        foreach (var refresher in refreshers)
        {
            if (!await refresher.TryRefreshAsync(cancellationToken))
            {
                return false;
            }
        }

        return true;
    }
}