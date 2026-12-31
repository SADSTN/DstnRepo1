using Microsoft.Extensions.Logging;
using MyAspireApp.ApiService.Shipping.Control;

namespace MyAspireApp.ApiService.Shipping.Ingestion;

public sealed class OutstandingRunReconciler(IRunControlStore runControlStore, ILogger<OutstandingRunReconciler> logger) : IOutstandingRunReconciler
{
    private readonly IRunControlStore _runControlStore = runControlStore;
    private readonly ILogger<OutstandingRunReconciler> _logger = logger;

    public async Task ReconcileAsync(CancellationToken cancellationToken)
    {
        var runs = await _runControlStore.GetOutstandingRunsAsync(cancellationToken);
        if (runs.Count > 0)
        {
            _logger.LogInformation("Reconciling {RunCount} outstanding run(s) before new admission.", runs.Count);
        }

        foreach (var run in runs)
        {
            if (run.State is RunState.Publishing or RunState.FailureRouting or RunState.ResultWritten)
            {
                _logger.LogInformation("Outstanding run {RunId} remains in state {RunState} and will block new admission until reconciled.", run.RunId, run.State);
            }
        }
    }
}