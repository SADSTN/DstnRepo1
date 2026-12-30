using MyAspireApp.ApiService.Shipping.Hosting;

namespace MyAspireApp.ApiService.Tests.Fakes;

internal sealed class FakeClock(DateTimeOffset utcNow) : ISystemClock
{
    public DateTimeOffset UtcNow { get; set; } = utcNow;
}