using MyAspireApp.ApiService.Shipping.Contracts;

namespace MyAspireApp.ApiService.Shipping.Csv;

public sealed record CsvParseResult(IReadOnlyList<ValidatedShippingRow> Rows, FileValidationFailure? FileFailure)
{
    public bool HasFileFailure => FileFailure is not null;
}