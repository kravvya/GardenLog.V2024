using GardenLog.SharedInfrastructure.MongoDB;
using GardenLog.SharedKernel.Interfaces;
using MongoDB.Driver;
using PlantCatalog.Domain.SeedVendorAggregate;

namespace PlantCatalog.Infrustructure.Data.Repositories;

public sealed class SeedVendorRepository(IUnitOfWork unitOfWork, ILogger<SeedVendorRepository> logger)
    : BaseRepository<SeedVendor>(unitOfWork, logger), ISeedVendorRepository
{
    protected override IMongoCollection<SeedVendor> GetCollection() =>
        _unitOfWork.GetCollection<IMongoCollection<SeedVendor>, SeedVendor>("SeedVendors");

    public Task<List<SeedVendor>> List(string owner, CancellationToken ct) =>
        Collection.Find(v => v.UserProfileId == owner)
            .SortBy(v => v.NormalizedName).ToListAsync(ct);

    public async Task<SeedVendor?> Get(string owner, string id, CancellationToken ct) =>
        await Collection.Find(v => v.UserProfileId == owner && v.Id == id).FirstOrDefaultAsync(ct);

    public async Task<string?> GetIdByNameAsync(string owner, string normalizedName, CancellationToken ct) =>
        await Collection.Find(v => v.UserProfileId == owner && v.NormalizedName == normalizedName)
            .Project(v => v.Id).FirstOrDefaultAsync(ct);
}
