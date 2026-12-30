namespace MyAspireApp.ApiService.Shipping.Control;

public readonly record struct AdmissionKey(DateOnly UtcDate)
{
    public override string ToString() => UtcDate.ToString("yyyy-MM-dd");
}