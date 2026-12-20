namespace PlantCatalog.Domain.SeedVendorAggregate;

public interface ISeedVendorRepository : IRepository<SeedVendor>
{
    Task<List<SeedVendor>> List(string owner, CancellationToken ct);
    Task<SeedVendor?> Get(string owner, string id, CancellationToken ct);
    Task<string?> GetIdByNameAsync(string owner, string normalizedName, CancellationToken ct);
}
