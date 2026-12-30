namespace MyAspireApp.ApiService.Shipping.Configuration;

public sealed class ShippingPollingOptions
{
    public TimeSpan Interval { get; set; } = TimeSpan.FromMinutes(15);
}