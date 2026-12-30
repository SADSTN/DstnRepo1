namespace MyAspireApp.ApiService.Shipping.Hosting;

public sealed class SystemClock : ISystemClock
{
    public DateTimeOffset UtcNow => DateTimeOffset.UtcNow;
}