namespace MyAspireApp.ApiService.Shipping.Contracts;

public sealed record RowValidationIssue(int SourceRowOrdinal, string Code, string Message);