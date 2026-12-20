using PlantCatalog.Contract.Base;

namespace PlantCatalog.Contract.Commands;

/// <summary>Add a seed source to the current user's directory.</summary>
public sealed record CreateSeedVendorCommand : SeedVendorBase;

/// <summary>Change a seed source.</summary>
public sealed record UpdateSeedVendorCommand : SeedVendorBase;
