using MyAspireApp.ApiService.Shipping.Contracts;

namespace MyAspireApp.ApiService.Shipping.Ups;

public sealed class UpsEstimateProcessor(IUpsEstimateCache cache, IUpsQuoteService quoteService) : IUpsEstimateProcessor
{
    public async Task<IReadOnlyList<UpsEstimateResult>> ProcessAsync(Guid runId, IReadOnlyList<ValidatedShippingRow> rows, CancellationToken cancellationToken)
    {
        var results = new List<UpsEstimateResult>(rows.Count);

        foreach (var row in rows)
        {
            if (!row.IsValid || row.NormalizedDestination is null)
            {
                results.Add(new UpsEstimateResult(
                    runId,
                    row.ShippingOrderInput.SourceRowOrdinal,
                    row.OriginalFields,
                    null,
                    new UpsEstimateFailure("RowInvalid", "Row was not eligible for UPS estimation.", false)));
                continue;
            }

            var request = new UpsEstimateRequest(runId, row.ShippingOrderInput, row.NormalizedDestination);
            if (cache.TryGet(request, out var cached))
            {
                ArgumentNullException.ThrowIfNull(cached);
                results.Add(new UpsEstimateResult(
                    runId,
                    row.ShippingOrderInput.SourceRowOrdinal,
                    row.OriginalFields,
                    new UpsEstimateSuccess(cached.Amount, cached.CurrencyCode, cached.DeliveryDate, FromCache: true),
                    null));
                continue;
            }

            try
            {
                var quote = await quoteService.GetQuoteAsync(request, cancellationToken);
                cache.Set(request, quote);
                results.Add(new UpsEstimateResult(
                    runId,
                    row.ShippingOrderInput.SourceRowOrdinal,
                    row.OriginalFields,
                    new UpsEstimateSuccess(quote.Amount, quote.CurrencyCode, quote.DeliveryDate, FromCache: false),
                    null));
            }
            catch (UpsOperationException ex)
            {
                results.Add(new UpsEstimateResult(
                    runId,
                    row.ShippingOrderInput.SourceRowOrdinal,
                    row.OriginalFields,
                    null,
                    new UpsEstimateFailure(ex.Code, ex.Message, ex.Retryable)));
            }
        }

        return results;
    }
}