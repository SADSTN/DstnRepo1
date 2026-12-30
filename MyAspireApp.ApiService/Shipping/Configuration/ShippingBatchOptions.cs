namespace MyAspireApp.ApiService.Shipping.Configuration;

public sealed class ShippingBatchOptions
{
    public long MaxInputBytes { get; set; } = 1_048_576;
    public int MaxRows { get; set; } = 5_000;
    public int ConfigFreshnessMinutes { get; set; } = 30;
}