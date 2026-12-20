namespace PlantCatalog.Contract.Base;

public abstract record SeedVendorBase
{
    public string Name { get; set; } = string.Empty;
    public string? WebSiteUrl { get; set; }
    public string? Notes { get; set; }
}
