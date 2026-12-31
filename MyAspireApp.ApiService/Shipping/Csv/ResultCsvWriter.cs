using System;
using System.Collections.Generic;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using MyAspireApp.ApiService.Shipping.Contracts;
using MyAspireApp.ApiService.Shipping.Graph;

namespace MyAspireApp.ApiService.Shipping.Csv;

public interface IResultCsvWriter
{
    ResultFilePayload Write(string sourceFileName, DateTimeOffset runStartedAtUtc, Guid runId, IReadOnlyList<UpsEstimateResult> rows);
}

public sealed class ResultCsvWriter : IResultCsvWriter
{
    private static readonly string[] HeaderColumns =
    [
        "SalesId",
        "CustAccount",
        "DeliveryAddressStreet",
        "DeliveryAddressCity",
        "DeliveryAddressState",
        "DeliveryAddressZipcode",
        "DeliveryAddressCountry",
        "ShipmentDate",
        "ShipmentCost",
        "DeliveryDate",
        "Notes"
    ];

    public ResultFilePayload Write(string sourceFileName, DateTimeOffset runStartedAtUtc, Guid runId, IReadOnlyList<UpsEstimateResult> rows)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(sourceFileName);
        ArgumentNullException.ThrowIfNull(rows);

        var orderedRows = rows.OrderBy(r => r.SourceRowOrdinal).ToArray();
        var builder = new StringBuilder();
        builder.AppendLine(string.Join(',', HeaderColumns));

        foreach (var row in orderedRows)
        {
            var estimate = row.Success;
            var shipmentCost = row.IsSuccess && estimate is not null
                ? estimate.Amount.ToString("0.00", CultureInfo.InvariantCulture)
                : string.Empty;
            var deliveryDate = row.IsSuccess && estimate is not null
                ? estimate.DeliveryDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)
                : string.Empty;
            var notes = row.IsSuccess ? string.Empty : row.Failure?.Message ?? string.Empty;
            var fields = row.OriginalFields;

            builder.AppendLine(string.Join(',',
                Escape(GetRequired(fields, "SalesId")),
                Escape(GetRequired(fields, "CustAccount")),
                Escape(GetRequired(fields, "DeliveryAddressStreet")),
                Escape(GetRequired(fields, "DeliveryAddressCity")),
                Escape(GetRequired(fields, "DeliveryAddressState")),
                Escape(GetRequired(fields, "DeliveryAddressZipcode")),
                Escape(GetRequired(fields, "DeliveryAddressCountry")),
                Escape(GetRequired(fields, "ShipmentDate")),
                Escape(shipmentCost),
                Escape(deliveryDate),
                Escape(notes)));
        }

        var baseName = System.IO.Path.GetFileNameWithoutExtension(sourceFileName);
        var fileName = $"{baseName}_shipping_{runStartedAtUtc.UtcDateTime:yyyyMMdd'T'HHmmssfff'Z'}_{runId:D}.csv";
        var bytes = Encoding.UTF8.GetBytes(builder.ToString());
        var sha = Convert.ToHexString(SHA256.HashData(bytes));
        return new ResultFilePayload(fileName, bytes, sha);
    }

    private static string Escape(string value)
    {
        if (value.Contains('"') || value.Contains(',') || value.Contains('\n') || value.Contains('\r'))
        {
            return $"\"{value.Replace("\"", "\"\"")}\"";
        }

        return value;
    }

    private static string GetRequired(IReadOnlyDictionary<string, string> fields, string key)
        => fields.TryGetValue(key, out var value) ? value : string.Empty;
}
