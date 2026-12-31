using System;
using FluentAssertions;
using MyAspireApp.ApiService.Shipping.Contracts;
using MyAspireApp.ApiService.Shipping.Csv;
using Xunit;

namespace MyAspireApp.ApiService.Tests.Shipping.Csv;

public sealed class ResultCsvWriterTests
{
    [Fact]
    public void Write_preserves_source_row_order_and_formats_partial_failures()
    {
        var runId = Guid.Parse("11111111-1111-1111-1111-111111111111");
        var startedAt = new DateTimeOffset(2026, 12, 30, 12, 34, 56, 789, TimeSpan.Zero);
        var writer = new ResultCsvWriter();
        var rows = new[]
        {
            new UpsEstimateResult(
                runId,
                2,
                new Dictionary<string, string>
                {
                    ["SalesId"] = "S-2",
                    ["CustAccount"] = "C-2",
                    ["DeliveryAddressStreet"] = "2 Main",
                    ["DeliveryAddressCity"] = "Austin",
                    ["DeliveryAddressState"] = "TX",
                    ["DeliveryAddressZipcode"] = "73301",
                    ["DeliveryAddressCountry"] = "US",
                    ["ShipmentDate"] = "2026-12-31"
                },
                null,
                new UpsEstimateFailure("InvalidDestination", "Invalid destination", false)),
            new UpsEstimateResult(
                runId,
                1,
                new Dictionary<string, string>
                {
                    ["SalesId"] = "S-1",
                    ["CustAccount"] = "C-1",
                    ["DeliveryAddressStreet"] = "1 Main",
                    ["DeliveryAddressCity"] = "Dallas",
                    ["DeliveryAddressState"] = "TX",
                    ["DeliveryAddressZipcode"] = "75001",
                    ["DeliveryAddressCountry"] = "US",
                    ["ShipmentDate"] = "2026-12-30"
                },
                new UpsEstimateSuccess(12.34m, "USD", new DateOnly(2027,1,2), false),
                null)
        };

        var payload = writer.Write("orders.csv", startedAt, runId, rows);
        var csv = System.Text.Encoding.UTF8.GetString(payload.Content).Replace("\r\n", "\n");

        payload.FileName.Should().Be("orders_shipping_20261230T123456789Z_11111111-1111-1111-1111-111111111111.csv");
        csv.Should().Contain("SalesId,CustAccount,DeliveryAddressStreet,DeliveryAddressCity,DeliveryAddressState,DeliveryAddressZipcode,DeliveryAddressCountry,ShipmentDate,ShipmentCost,DeliveryDate,Notes\n");
        csv.Should().Contain("S-1,C-1,1 Main,Dallas,TX,75001,US,2026-12-30,12.34,2027-01-02,\n");
        csv.Should().Contain("S-2,C-2,2 Main,Austin,TX,73301,US,2026-12-31,,,Invalid destination\n");
        csv.IndexOf("S-1", StringComparison.Ordinal).Should().BeLessThan(csv.IndexOf("S-2", StringComparison.Ordinal));
    }
}
