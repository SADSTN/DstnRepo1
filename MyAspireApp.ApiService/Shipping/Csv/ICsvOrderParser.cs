namespace MyAspireApp.ApiService.Shipping.Csv;

public interface ICsvOrderParser
{
    Task<CsvParseResult> ParseAsync(byte[] csvBytes, string sourceItemId, string sourceFileName, DateOnly utcToday, int maxRows, CancellationToken cancellationToken);
}