var builder = DistributedApplication.CreateBuilder(args);

builder.AddAzureContainerAppEnvironment("env");

var keyVault = builder.AddAzureKeyVault("keyvault");
var appConfig = builder.AddAzureAppConfiguration("appconfig");

var apiService = builder.AddDotnetProject("apiservice", "../MyAspireApp.ApiService/MyAspireApp.ApiService.csproj")
    .WithHttpHealthCheck("/health")
    .WithReference(keyVault)
    .WithReference(appConfig)
    .WaitFor(keyVault)
    .WaitFor(appConfig);

builder.Build().Run();