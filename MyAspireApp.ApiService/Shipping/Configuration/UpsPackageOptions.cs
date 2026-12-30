namespace MyAspireApp.ApiService.Shipping.Configuration;

public sealed class UpsPackageOptions
{
    public string PackagingType { get; set; } = "02";
    public int PackageCount { get; set; } = 1;
    public decimal Weight { get; set; } = 1m;
    public string WeightUnit { get; set; } = "LBS";
    public decimal Length { get; set; } = 1m;
    public decimal Width { get; set; } = 1m;
    public decimal Height { get; set; } = 1m;
    public string DimensionUnit { get; set; } = "IN";
    public bool ResidentialIndicator { get; set; }
}