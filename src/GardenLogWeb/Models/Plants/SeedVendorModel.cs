namespace GardenLogWeb.Models.Plants;

public record SeedVendorModel : SeedVendorViewModel
{
    public static string DisplayName(IEnumerable<SeedVendorModel> vendors, string? id, string? snapshot)
    {
        var vendor = vendors.FirstOrDefault(v => v.SeedVendorId == id);
        if (vendor != null) return vendor.Name;
        return string.IsNullOrWhiteSpace(snapshot) ? "Source unavailable" : $"{snapshot} (Unavailable)";
    }
}
