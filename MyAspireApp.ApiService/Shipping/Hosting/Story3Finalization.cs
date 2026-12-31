using MyAspireApp.ApiService.Shipping.Contracts;
using MyAspireApp.ApiService.Shipping.Control;
using MyAspireApp.ApiService.Shipping.Csv;
using MyAspireApp.ApiService.Shipping.Graph;

namespace MyAspireApp.ApiService.Shipping.Hosting;

public interface IShippingRunFinalizer
{
    Task<Story3RunCompletion> FinalizeAsync(
        Guid runId,
        string sourceFileName,
        string sourceItemId,
        string sourceETag,
        DateTimeOffset runStartedAtUtc,
        FileValidationFailure? fileFailure,
        IReadOnlyList<UpsEstimateResult> estimateResults,
        CancellationToken cancellationToken);
}

public sealed record Story3RunCompletion(
    Guid RunId,
    RunState State,
    string? ResultItemId = null,
    SourceRouteDestination? RoutedTo = null,
    bool IsPending = false);

public sealed class ShippingRunFinalizer(
    IRunControlStore runControlStore,
    IResultCsvWriter resultCsvWriter,
    ISharePointResultPublisher resultPublisher,
    ISharePointRoutingService routingService) : IShippingRunFinalizer
{
    public async Task<Story3RunCompletion> FinalizeAsync(
        Guid runId,
        string sourceFileName,
        string sourceItemId,
        string sourceETag,
        DateTimeOffset runStartedAtUtc,
        FileValidationFailure? fileFailure,
        IReadOnlyList<UpsEstimateResult> estimateResults,
        CancellationToken cancellationToken)
    {
        var runs = await runControlStore.GetOutstandingRunsAsync(cancellationToken);
        var manifest = runs.FirstOrDefault(run => run.RunId == runId)
            ?? new RunManifest(runId, string.Empty, sourceItemId, sourceETag, null, runStartedAtUtc, RunState.Processing, null, null, null, null, 0);

        if (manifest.State is RunState.SourceRouted or RunState.Failed)
        {
            return new Story3RunCompletion(
                runId,
                manifest.State,
                manifest.ResultItemId,
                manifest.State == RunState.SourceRouted ? SourceRouteDestination.Processed : SourceRouteDestination.Failed,
                IsPending: false);
        }

        if (manifest.State == RunState.ResultWritten && !string.IsNullOrWhiteSpace(manifest.ResultItemId))
        {
            var resumedProcessedRoute = await routingService.RouteAsync(
                new SourceRouteRequest(runId, sourceItemId, sourceETag, SourceRouteDestination.Processed),
                cancellationToken);

            var routedState = resumedProcessedRoute.Confirmed ? RunState.SourceRouted : RunState.FailureRouting;
            await runControlStore.UpsertRunManifestAsync(manifest with { State = routedState }, cancellationToken);

            return new Story3RunCompletion(
                runId,
                routedState,
                manifest.ResultItemId,
                SourceRouteDestination.Processed,
                IsPending: !resumedProcessedRoute.Confirmed);
        }

        if (manifest.State == RunState.FailureRouting)
        {
            var destination = string.IsNullOrWhiteSpace(manifest.ResultItemId)
                ? SourceRouteDestination.Failed
                : SourceRouteDestination.Processed;

            var reroute = await routingService.RouteAsync(
                new SourceRouteRequest(runId, sourceItemId, sourceETag, destination),
                cancellationToken);

            var reroutedState = reroute.Confirmed
                ? destination == SourceRouteDestination.Processed ? RunState.SourceRouted : RunState.Failed
                : RunState.FailureRouting;

            await runControlStore.UpsertRunManifestAsync(manifest with { State = reroutedState }, cancellationToken);

            return new Story3RunCompletion(
                runId,
                reroutedState,
                manifest.ResultItemId,
                destination,
                IsPending: !reroute.Confirmed);
        }

        if (fileFailure is not null)
        {
            var route = await routingService.RouteAsync(
                new SourceRouteRequest(runId, sourceItemId, sourceETag, SourceRouteDestination.Failed),
                cancellationToken);

            var failedState = route.Confirmed ? RunState.Failed : RunState.FailureRouting;
            await runControlStore.UpsertRunManifestAsync(manifest with { State = failedState }, cancellationToken);

            return new Story3RunCompletion(runId, failedState, RoutedTo: SourceRouteDestination.Failed, IsPending: !route.Confirmed);
        }

        if (manifest.State == RunState.Publishing && !string.IsNullOrWhiteSpace(manifest.ResultName))
        {
            await runControlStore.UpsertRunManifestAsync(manifest with { State = RunState.Superseded }, cancellationToken);
            return new Story3RunCompletion(runId, RunState.Superseded, manifest.ResultItemId, IsPending: true);
        }

        var payload = resultCsvWriter.Write(sourceFileName, runStartedAtUtc, runId, estimateResults);
        var publishingManifest = manifest with
        {
            State = RunState.Publishing,
            ResultName = payload.FileName,
            ExpectedResultSize = payload.Size,
            ExpectedResultSha256 = payload.Sha256Hex,
            RowCount = estimateResults.Count
        };
        await runControlStore.UpsertRunManifestAsync(publishingManifest, cancellationToken);

        var published = await resultPublisher.PublishAsync(
            new ResultPublishIntent(runId, payload.FileName, payload.Size, payload.Sha256Hex),
            payload,
            cancellationToken);

        var resultWrittenManifest = publishingManifest with
        {
            State = RunState.ResultWritten,
            ResultItemId = published.ResultItemId
        };
        await runControlStore.UpsertRunManifestAsync(resultWrittenManifest, cancellationToken);

        var finalProcessedRoute = await routingService.RouteAsync(
            new SourceRouteRequest(runId, sourceItemId, sourceETag, SourceRouteDestination.Processed),
            cancellationToken);

        var finalState = finalProcessedRoute.Confirmed ? RunState.SourceRouted : RunState.FailureRouting;
        await runControlStore.UpsertRunManifestAsync(resultWrittenManifest with { State = finalState }, cancellationToken);

        return new Story3RunCompletion(
            runId,
            finalState,
            published.ResultItemId,
            SourceRouteDestination.Processed,
            IsPending: !finalProcessedRoute.Confirmed);
    }
}