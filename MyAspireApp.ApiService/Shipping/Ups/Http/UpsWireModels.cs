using System.Text.Json.Serialization;

namespace MyAspireApp.ApiService.Shipping.Ups.Http;

public sealed class UpsOAuthResponse
{
    [JsonPropertyName("access_token")]
    public string AccessToken { get; set; } = string.Empty;

    [JsonPropertyName("token_type")]
    public string TokenType { get; set; } = string.Empty;

    [JsonPropertyName("expires_in")]
    public string ExpiresIn { get; set; } = string.Empty;
}

public sealed class UpsRatingResponse
{
    public UpsRatingEnvelope? RateResponse { get; set; }
}

public sealed class UpsRatingEnvelope
{
    public UpsResponseStatus? Response { get; set; }
    public List<UpsRatedShipment> RatedShipment { get; set; } = [];
}

public sealed class UpsResponseStatus
{
    public string? ResponseStatus { get; set; }
}

public sealed class UpsRatedShipment
{
    public UpsService? Service { get; set; }
    public UpsCharge? TotalCharges { get; set; }
    public UpsNegotiatedRateCharges? NegotiatedRateCharges { get; set; }
}

public sealed class UpsService
{
    public string? Code { get; set; }
}

public sealed class UpsCharge
{
    public string? MonetaryValue { get; set; }
    public string? CurrencyCode { get; set; }
}

public sealed class UpsNegotiatedRateCharges
{
    public UpsCharge? TotalCharge { get; set; }
}

public sealed class UpsTransitResponse
{
    public UpsTransitEnvelope? EmsResponse { get; set; }
}

public sealed class UpsTransitEnvelope
{
    public List<UpsTransitServiceLevel> Services { get; set; } = [];
}

public sealed class UpsTransitServiceLevel
{
    public string? ServiceLevel { get; set; }
    public string? DeliveryDate { get; set; }
}