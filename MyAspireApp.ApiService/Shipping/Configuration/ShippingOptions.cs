namespace MyAspireApp.ApiService.Shipping.Configuration;

public sealed class ShippingOptions
{
    public const string SectionName = "Shipping";

    public ShippingPollingOptions Polling { get; set; } = new();
    public ShippingBatchOptions Batch { get; set; } = new();
    public ShippingGraphOptions Graph { get; set; } = new();
    public ShippingConfigOptions Config { get; set; } = new();
    public ShippingUpsOptions UPS { get; set; } = new();
    public ShippingRetryOptions Retry { get; set; } = new();
    public ShippingCacheOptions Cache { get; set; } = new();
}