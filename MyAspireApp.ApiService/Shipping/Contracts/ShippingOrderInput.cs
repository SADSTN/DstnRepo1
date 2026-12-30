namespace MyAspireApp.ApiService.Shipping.Contracts;

public sealed record ShippingOrderInput(
    string SalesId,
    string CustAccount,
    string DeliveryAddressStreet,
    string DeliveryAddressCity,
    string DeliveryAddressState,
    string DeliveryAddressZipcode,
    string DeliveryAddressCountry,
    DateOnly ShipmentDate,
    int SourceRowOrdinal);