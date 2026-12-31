using Azure.Identity;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.Configuration.AzureAppConfiguration;
using MyAspireApp.ApiService.Options;
using MyAspireApp.ApiService.Shipping.Configuration;
using MyAspireApp.ApiService.Shipping.Contracts;
using MyAspireApp.ApiService.Shipping.Control;
using MyAspireApp.ApiService.Shipping.Csv;
using MyAspireApp.ApiService.Shipping.Graph;
using MyAspireApp.ApiService.Shipping.Hosting;
using MyAspireApp.ApiService.Shipping.Ingestion;
using MyAspireApp.ApiService.Shipping.Ups;
using MyAspireApp.ApiService.Shipping.Ups.Http;

var builder = WebApplication.CreateBuilder(args);

var credential = new DefaultAzureCredential();

var appConfigurationEndpoint = builder.Configuration["Endpoints:AppConfiguration"];
var appConfigurationConnectionString = builder.Configuration["ConnectionStrings:appconfig"];

if (Uri.TryCreate(appConfigurationEndpoint, UriKind.Absolute, out var appConfigurationEndpointUri))
{
    builder.Configuration.AddAzureAppConfiguration(options =>
    {
        options.Connect(appConfigurationEndpointUri, credential)
            .ConfigureKeyVault(kv => kv.SetCredential(credential));
    });
}
else if (!string.IsNullOrWhiteSpace(appConfigurationConnectionString))
{
    builder.Configuration.AddAzureAppConfiguration(options =>
    {
        options.Connect(appConfigurationConnectionString)
            .ConfigureKeyVault(kv => kv.SetCredential(credential));
    });
}

try
{
    builder.Configuration.AddAzureKeyVaultSecrets(connectionName: "keyvault");
}
catch (InvalidOperationException)
{
    // Allow local startup when Aspire has not injected the Key Vault connection.
}

// Add service defaults & Aspire client integrations.
builder.AddServiceDefaults();

// Add services to the container.
builder.Services.AddProblemDetails();

// Learn more about configuring OpenAPI at https://aka.ms/aspnet/openapi
builder.Services.AddOpenApi();
builder.Services.AddAzureAppConfiguration();

builder.Services.AddOptions<UpsOptions>()
    .Bind(builder.Configuration.GetSection(UpsOptions.SectionName));

var shippingOptionsBuilder = builder.Services
    .AddOptions<ShippingOptions>()
    .Bind(builder.Configuration.GetSection(ShippingOptions.SectionName));

var isLocalLikeEnvironment =
    builder.Environment.IsDevelopment() ||
    string.Equals(builder.Environment.EnvironmentName, "Local", StringComparison.OrdinalIgnoreCase);

if (!isLocalLikeEnvironment)
{
    shippingOptionsBuilder.ValidateOnStart();
}

builder.Services.AddSingleton<ISystemClock, SystemClock>();
builder.Services.AddSingleton<IRunControlStore, SharePointRunControlStore>();
builder.Services.AddSingleton<AddressNormalizer>();
builder.Services.AddSingleton<IPreauthenticatedContentClient, PreauthenticatedContentClient>();
builder.Services.AddSingleton<IUpsRequestGate, NoOpUpsRequestGate>();
builder.Services.AddSingleton<IIncomingFileSelector, IncomingFileSelector>();
builder.Services.AddSingleton<IOutstandingRunReconciler, OutstandingRunReconciler>();
builder.Services.AddSingleton<ClaimCoordinator>();
builder.Services.AddSingleton<ICsvOrderParser, CsvOrderParser>();
builder.Services.AddSingleton<IResultCsvWriter, ResultCsvWriter>();
builder.Services.AddSingleton<ISharePointResultPublisher, SharePointResultPublisher>();
builder.Services.AddSingleton<ISharePointRoutingService, SharePointRoutingService>();
builder.Services.AddSingleton<IShippingRunFinalizer, ShippingRunFinalizer>();
builder.Services.AddMemoryCache();
builder.Services.AddSingleton<UpsEstimateCacheKeyFactory>();
builder.Services.AddSingleton<IUpsEstimateCache, UpsEstimateCache>();
builder.Services.AddSingleton<IUpsTokenProvider, UpsTokenProvider>();
builder.Services.AddSingleton<IUpsQuoteService, UpsQuoteService>();
builder.Services.AddSingleton<IUpsEstimateProcessor, UpsEstimateProcessor>();
builder.Services.AddShippingHttpClient<ISharePointGraphClient, SharePointGraphClient>("sharepoint-graph");
builder.Services.AddHttpClient<IUpsOAuthClient, UpsOAuthClient>("ups-oauth", client =>
{
    var upsOptions = builder.Configuration.GetSection(ShippingOptions.SectionName).Get<ShippingOptions>()?.UPS ?? new ShippingUpsOptions();
    if (Uri.TryCreate(upsOptions.ResolveBaseUrl(), UriKind.Absolute, out var uri))
    {
        client.BaseAddress = uri;
    }
});
builder.Services.AddHttpClient<IUpsRatingClient, UpsRatingClient>("ups-rating", client =>
{
    var upsOptions = builder.Configuration.GetSection(ShippingOptions.SectionName).Get<ShippingOptions>()?.UPS ?? new ShippingUpsOptions();
    if (Uri.TryCreate(upsOptions.ResolveBaseUrl(), UriKind.Absolute, out var uri))
    {
        client.BaseAddress = uri;
    }
});
builder.Services.AddHttpClient<IUpsTransitClient, UpsTransitClient>("ups-transit", client =>
{
    var upsOptions = builder.Configuration.GetSection(ShippingOptions.SectionName).Get<ShippingOptions>()?.UPS ?? new ShippingUpsOptions();
    if (Uri.TryCreate(upsOptions.ResolveBaseUrl(), UriKind.Absolute, out var uri))
    {
        client.BaseAddress = uri;
    }
});
builder.Services.AddHostedService<ShippingBatchWorker>();

var app = builder.Build();

// Configure the HTTP request pipeline.
app.UseExceptionHandler();
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

string[] summaries = ["Freezing", "Bracing", "Chilly", "Cool", "Mild", "Warm", "Balmy", "Hot", "Sweltering", "Scorching"];

app.MapGet("/", () => "API service is running. Navigate to /weatherforecast to see sample data.");

app.MapGet("/weatherforecast", () =>
{
    var forecast = Enumerable.Range(1, 5).Select(index =>
        new WeatherForecast
        (
            DateOnly.FromDateTime(DateTime.Now.AddDays(index)),
            Random.Shared.Next(-20, 55),
            summaries[Random.Shared.Next(summaries.Length)]
        ))
        .ToArray();
    return forecast;
})
.WithName("GetWeatherForecast");

app.MapGet("/config-check", (IConfiguration configuration) => Results.Ok(new
{
    HasSharePointSiteUrl = !string.IsNullOrWhiteSpace(configuration["SharePoint:SiteUrl"]),
    HasUpsClientId = !string.IsNullOrWhiteSpace(configuration[$"{UpsOptions.SectionName}:ClientId"]),
    HasUpsBaseUrl = !string.IsNullOrWhiteSpace(configuration[$"{UpsOptions.SectionName}:BaseUrl"]),
    HasUpsSecret = !string.IsNullOrWhiteSpace(configuration[$"{UpsOptions.SectionName}:ClientSecret"])
}));

app.MapDefaultEndpoints();

app.Run();

record WeatherForecast(DateOnly Date, int TemperatureC, string? Summary)
{
    public int TemperatureF => 32 + (int)(TemperatureC / 0.5556);
}
