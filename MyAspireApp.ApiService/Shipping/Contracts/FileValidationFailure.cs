namespace MyAspireApp.ApiService.Shipping.Contracts;

public sealed record FileValidationFailure(string Code, string Message, string SourceItemId, string SourceFileName);