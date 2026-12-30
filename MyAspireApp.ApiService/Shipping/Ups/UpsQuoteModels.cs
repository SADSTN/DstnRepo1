namespace MyAspireApp.ApiService.Shipping.Ups;

public sealed record UpsQuote(decimal Amount, string CurrencyCode, DateOnly DeliveryDate);

public sealed record UpsOAuthToken(string AccessToken, string TokenType, int ExpiresInSeconds);

public sealed record UpsRatingQuote(string ServiceCode, decimal Amount, string CurrencyCode);

public sealed record UpsTransitQuote(string ServiceCode, DateOnly DeliveryDate);