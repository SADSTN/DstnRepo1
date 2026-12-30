using System.Globalization;
using System.Text;
using CsvHelper;
using CsvHelper.Configuration;
using MyAspireApp.ApiService.Shipping.Contracts;

namespace MyAspireApp.ApiService.Shipping.Csv;

public sealed class CsvOrderParser(AddressNormalizer normalizer) : ICsvOrderParser
{
    private static readonly string[] RequiredHeaders =
    [
        "SalesId",
        "CustAccount",
        "DeliveryAddressStreet",
        "DeliveryAddressCity",
        "DeliveryAddressState",
        "DeliveryAddressZipcode",
        "DeliveryAddressCountry",
        "ShipmentDate"
    ];

    private readonly AddressNormalizer _normalizer = normalizer;

    public Task<CsvParseResult> ParseAsync(byte[] csvBytes, string sourceItemId, string sourceFileName, DateOnly utcToday, int maxRows, CancellationToken cancellationToken)
    {
        using var memory = new MemoryStream(csvBytes);
        using var reader = new StreamReader(memory, Encoding.UTF8, true, leaveOpen: false);

        var config = new CsvConfiguration(CultureInfo.InvariantCulture)
        {
            BadDataFound = _ => { },
            MissingFieldFound = null,
            HeaderValidated = null,
            DetectDelimiter = false,
            TrimOptions = TrimOptions.None
        };

        using var csv = new CsvReader(reader, config);

        try
        {
            if (!csv.Read() || !csv.ReadHeader() || csv.HeaderRecord is null)
            {
                return Task.FromResult(Fail("MalformedCsv", "CSV input is structurally unreadable."));
            }
        }
        catch (ReaderException)
        {
            return Task.FromResult(Fail("MalformedCsv", "CSV input is structurally unreadable."));
        }

        var headerRecord = csv.HeaderRecord;
        if (headerRecord.Distinct(StringComparer.Ordinal).Count() != headerRecord.Length)
        {
            return Task.FromResult(Fail("DuplicateHeader", "CSV contains duplicate headers."));
        }

        if (RequiredHeaders.Except(headerRecord, StringComparer.Ordinal).Any())
        {
            return Task.FromResult(Fail("MissingHeader", "CSV is missing one or more required headers."));
        }

        var rows = new List<ValidatedShippingRow>();
        var ordinal = 0;

        try
        {
            while (csv.Read())
            {
                ordinal++;
                if (ordinal > maxRows)
                {
                    return Task.FromResult(Fail("RowLimitExceeded", "CSV contains more than 5000 data rows."));
                }

                var fields = RequiredHeaders.ToDictionary(header => header, header => csv.GetField(header) ?? string.Empty, StringComparer.Ordinal);
                var issues = new List<RowValidationIssue>();

                if (!DateOnly.TryParseExact(fields["ShipmentDate"], "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var shipmentDate))
                {
                    issues.Add(new RowValidationIssue(ordinal, "InvalidShipmentDate", "ShipmentDate must use yyyy-MM-dd."));
                    shipmentDate = default;
                }
                else if (shipmentDate < utcToday)
                {
                    issues.Add(new RowValidationIssue(ordinal, "PastShipmentDate", "ShipmentDate cannot be earlier than the current UTC date."));
                }

                var (destination, destinationIssue) = _normalizer.Normalize(
                    fields["DeliveryAddressStreet"],
                    fields["DeliveryAddressCity"],
                    fields["DeliveryAddressState"],
                    fields["DeliveryAddressZipcode"],
                    fields["DeliveryAddressCountry"]);

                if (destinationIssue is not null)
                {
                    issues.Add(new RowValidationIssue(ordinal, "InvalidDestination", destinationIssue));
                }

                var input = new ShippingOrderInput(
                    fields["SalesId"],
                    fields["CustAccount"],
                    fields["DeliveryAddressStreet"],
                    fields["DeliveryAddressCity"],
                    fields["DeliveryAddressState"],
                    fields["DeliveryAddressZipcode"],
                    fields["DeliveryAddressCountry"],
                    shipmentDate,
                    ordinal);

                rows.Add(new ValidatedShippingRow(input, issues.Count == 0 ? destination : null, issues, fields));
            }
        }
        catch (ReaderException)
        {
            return Task.FromResult(Fail("MalformedCsv", "CSV input is structurally unreadable."));
        }

        return Task.FromResult(new CsvParseResult(rows, null));

        CsvParseResult Fail(string code, string message) => new([], new FileValidationFailure(code, message, sourceItemId, sourceFileName));
    }
}