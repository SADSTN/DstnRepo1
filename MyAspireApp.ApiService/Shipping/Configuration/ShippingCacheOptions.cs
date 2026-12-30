namespace MyAspireApp.ApiService.Shipping.Configuration;

public sealed class ShippingCacheOptions
{
    public TimeSpan Ttl { get; set; } = TimeSpan.FromHours(24);
}