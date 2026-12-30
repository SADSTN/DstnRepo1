using System.Text;
using FluentAssertions;
using MyAspireApp.ApiService.Shipping.Csv;
using Xunit;

namespace MyAspireApp.ApiService.Tests.Csv;

public sealed class CsvOrderParserTests
{
    private readonly CsvOrderParser _parser = new(new AddressNormalizer());

    [Fact]
    public async Task AssignsDistinctSourceRowOrdinalsToDuplicateRows()
    {
        var csv = "SalesId,CustAccount,DeliveryAddressStreet,DeliveryAddressCity,DeliveryAddressState,DeliveryAddressZipcode,DeliveryAddressCountry,ShipmentDate\n"
            + "100,ACCT, 1 Main St ,New   York,ny,00501,us,2026-12-30\n"
            + "100,ACCT, 1 Main St ,New   York,ny,00501,us,2026-12-30\n";

        var result = await _parser.ParseAsync(Encoding.UTF8.GetBytes(csv), "item-1", "orders.csv", new DateOnly(2026, 12, 30), 5000, CancellationToken.None);

        result.FileFailure.Should().BeNull();
        result.Rows.Select(static row => row.ShippingOrderInput.SourceRowOrdinal).Should().Equal(1, 2);
    }

    [Fact]
    public async Task ReturnsFileFailureForMalformedHeaders()
    {
        var csv = "SalesId,CustAccount,DeliveryAddressStreet,DeliveryAddressStreet,DeliveryAddressState,DeliveryAddressZipcode,DeliveryAddressCountry,ShipmentDate\n"
            + "100,ACCT,1 Main St,1 Main St,NY,00501,US,2026-12-30\n";

        var result = await _parser.ParseAsync(Encoding.UTF8.GetBytes(csv), "item-1", "orders.csv", new DateOnly(2026, 12, 30), 5000, CancellationToken.None);

        result.FileFailure.Should().NotBeNull();
        result.FileFailure!.Code.Should().Be("DuplicateHeader");
    }
}