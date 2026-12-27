var builder = DistributedApplication.CreateBuilder(args);

var apiService = builder.AddDotnetProject("apiservice", "../MyAspireApp.ApiService/MyAspireApp.ApiService.csproj")
    .WithHttpHealthCheck("/health");

builder.Build().Run();
