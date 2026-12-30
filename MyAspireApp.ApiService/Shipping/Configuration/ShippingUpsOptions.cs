namespace MyAspireApp.ApiService.Shipping.Configuration;

public sealed class ShippingUpsOptions
{
    public string Environment { get; set; } = "Sandbox";
    public string SandboxBaseUrl { get; set; } = "<UPS_SANDBOX_HOST_FROM_PORTAL>";
    public string ProductionBaseUrl { get; set; } = "<UPS_PRODUCTION_HOST_FROM_PORTAL>";
    public string OAuthTokenPath { get; set; } = "<APPROVED_TOKEN_PATH>";
    public string OAuthClientId { get; set; } = "<UPS_CLIENT_ID_SECRET_OR_SECURE_SETTING>";
    public string OAuthClientSecret { get; set; } = "<UPS_CLIENT_SECRET>";
    public string RatingPath { get; set; } = "<APPROVED_RATING_PATH_AND_VERSION>";
    public string RatingVersion { get; set; } = "v2409";
    public string TransitPath { get; set; } = "<APPROVED_TRANSIT_PATH_AND_VERSION>";
    public string TransitVersion { get; set; } = "v1";
    public string AccountNumber { get; set; } = "<ACCOUNT_NUMBER>";
    public string RateMode { get; set; } = "Negotiated";
    public string ServiceCode { get; set; } = "<SERVICE_SELECTION>";
    public string TransitServiceCode { get; set; } = "<SERVICE_SELECTION>";
    public string CredentialRevision { get; set; } = "v1";
    public string MerchantId { get; set; } = string.Empty;
    public UpsOriginOptions Origin { get; set; } = new();
    public UpsPackageOptions Package { get; set; } = new();

    public string ResolveBaseUrl() =>
        string.Equals(Environment, "Production", StringComparison.OrdinalIgnoreCase)
            ? ProductionBaseUrl
            : SandboxBaseUrl;
}