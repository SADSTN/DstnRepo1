using Microsoft.Extensions.Configuration.AzureAppConfiguration;

namespace MyAspireApp.ApiService.Tests.Fakes;

internal sealed class NoOpConfigurationRefresherProvider : IConfigurationRefresherProvider
{
    public IEnumerable<IConfigurationRefresher> Refreshers { get; } = [];
}