namespace MyAspireApp.ApiService.Options;

public sealed class UpsOptions
{
    public const string SectionName = "Ups";

    public string ClientId { get; init; } = string.Empty;

    public string ClientSecret { get; init; } = string.Empty;

    public string BaseUrl { get; init; } = string.Empty;

    public string? TokenUrl { get; init; }
}