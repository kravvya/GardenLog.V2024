using PlantCatalog.Contract.Base;

namespace PlantCatalog.Domain.SeedVendorAggregate;

public sealed class SeedVendor : IEntity
{
    public string Id { get; set; } = Guid.NewGuid().ToString();
    public string UserProfileId { get; private set; } = string.Empty;
    public string Name { get; private set; } = string.Empty;
    public string NormalizedName { get; private set; } = string.Empty;
    public string? WebSiteUrl { get; private set; }
    public string? Notes { get; private set; }

    private SeedVendor() { }

    public static SeedVendor Create(string owner, SeedVendorBase command)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(owner);
        var vendor = new SeedVendor { UserProfileId = owner };
        vendor.Update(command);
        return vendor;
    }

    public void Update(SeedVendorBase command)
    {
        Name = command.Name.Trim();
        NormalizedName = Name.ToUpperInvariant();
        WebSiteUrl = command.WebSiteUrl?.Trim();
        Notes = command.Notes;
    }
}
