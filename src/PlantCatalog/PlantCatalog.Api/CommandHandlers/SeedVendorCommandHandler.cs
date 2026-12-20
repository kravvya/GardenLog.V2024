using GardenLog.SharedKernel.Interfaces;
using PlantCatalog.Contract.Base;
using PlantCatalog.Domain.SeedVendorAggregate;

namespace PlantCatalog.Api.CommandHandlers;

public interface ISeedVendorCommandHandler
{
    Task<string?> Save(string owner, string? id, SeedVendorBase command, CancellationToken ct);
}

public sealed class SeedVendorCommandHandler(ISeedVendorRepository repository, IUnitOfWork unitOfWork) : ISeedVendorCommandHandler
{
    public async Task<string?> Save(string owner, string? id, SeedVendorBase command, CancellationToken ct)
    {
        SeedVendor vendor;
        if (id == null)
            vendor = SeedVendor.Create(owner, command);
        else
        {
            var existing = await repository.Get(owner, id, ct);
            if (existing == null) return null;
            vendor = existing;
            vendor.Update(command);
        }

        var existingId = await repository.GetIdByNameAsync(owner, vendor.NormalizedName, ct);
        if (existingId != null && existingId != id)
            throw new ArgumentException("A seed vendor with this name already exists.", nameof(command.Name));

        if (id == null) repository.Add(vendor);
        else repository.Update(vendor);
        await unitOfWork.SaveChangesAsync();
        return vendor.Id;
    }
}
