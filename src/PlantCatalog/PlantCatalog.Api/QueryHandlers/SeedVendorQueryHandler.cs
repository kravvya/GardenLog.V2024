using PlantCatalog.Domain.SeedVendorAggregate;

namespace PlantCatalog.Api.QueryHandlers;

public interface ISeedVendorQueryHandler
{
    Task<IEnumerable<SeedVendorViewModel>> List(string owner, CancellationToken ct);
    Task<SeedVendorViewModel?> Get(string owner, string id, CancellationToken ct);
}

public sealed class SeedVendorQueryHandler(ISeedVendorRepository repository) : ISeedVendorQueryHandler
{
    public async Task<IEnumerable<SeedVendorViewModel>> List(string owner, CancellationToken ct) =>
        (await repository.List(owner, ct)).Select(ToView);

    public async Task<SeedVendorViewModel?> Get(string owner, string id, CancellationToken ct) =>
        await repository.Get(owner, id, ct) is { } vendor ? ToView(vendor) : null;

    internal static SeedVendorViewModel ToView(SeedVendor vendor) => new()
    {
        SeedVendorId = vendor.Id,
        Name = vendor.Name,
        WebSiteUrl = vendor.WebSiteUrl,
        Notes = vendor.Notes
    };
}
