namespace MyAspireApp.ApiService.Shipping.Configuration;

public sealed class UpsOriginOptions
{
    public string Street { get; set; } = "<SHIP_FROM_STREET>";
    public string City { get; set; } = "<SHIP_FROM_CITY>";
    public string StateOrProvince { get; set; } = "<SHIP_FROM_STATE>";
    public string PostalCode { get; set; } = "<SHIP_FROM_POSTAL_CODE>";
    public string CountryCode { get; set; } = "<SHIP_FROM_COUNTRY>";
}