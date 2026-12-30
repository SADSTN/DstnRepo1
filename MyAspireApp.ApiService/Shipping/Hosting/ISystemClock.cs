namespace MyAspireApp.ApiService.Shipping.Hosting;

public interface ISystemClock
{
    DateTimeOffset UtcNow { get; }
}