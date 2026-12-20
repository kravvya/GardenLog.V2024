using System.ComponentModel;
using System.Text.Json;
using GardenLog.Mcp.Application.Services;
using GardenLog.Mcp.Infrastructure.ApiClients;
using ModelContextProtocol.Server;
using PlantCatalog.Contract.Commands;
using PlantCatalog.Contract.Enum;
using PlantCatalog.Contract.Validators;
using PlantCatalog.Contract.ViewModels;
using PlantHarvest.Contract.Commands;
using HarvestMethod = PlantHarvest.Contract.Enum.PlantingMethodEnum;

namespace GardenLog.Mcp.Application.Tools;

public sealed record PlanPlantPreview(string Status, string Message,
    CreatePlantHarvestCycleCommand? Planting = null, CreatePlantVarietyCommand? NewVariety = null,
    string? ExistingPlantingId = null);

[McpServerToolType]
public class PreviewPlanPlantTool(IPlantCatalogApiClient catalog, IPlantHarvestApiClient harvest,
    IUserContextAccessor user, ILogger<PreviewPlanPlantTool> logger)
{
    [McpServerTool(Name = "preview_plan_plant", ReadOnly = true, UseStructuredContent = true)]
    [Description("Preview one planting without writing. Resolve the existing plant, instruction, variety and seed source. Show results and obtain user approval before add_plan_plant.")]
    public async Task<PlanPlantPreview> ExecuteAsync(
        string harvestCycleId, string plantName,
        [Description("Indoors, Direct Sow or Transplant.")] string plantingMethod,
        [Description("Spring, Early Summer, Summer, Fall or Late Fall.")] string harvestSeason,
        string? varietyName = null,
        [Description("Optional seed vendor name or HTTP(S) product URL.")] string? seedSource = null,
        int? desiredNumberOfPlants = null, string? notes = null,
        [Description("User-supplied title for a missing variety (10-100 characters).")] string? varietyTitle = null,
        [Description("Use only to resolve a tie between matching instructions.")] string? growInstructionId = null,
        [Description("Refresh cached catalog data after corrections in GardenLogWeb.")] bool refresh = false,
        CancellationToken cancellationToken = default)
    {
        var userId = user.GetUserId();
        if (string.IsNullOrWhiteSpace(userId) || string.IsNullOrWhiteSpace(user.GetJwtToken()))
            return new("Error", "Sign in to GardenLog before previewing a planting.");
        if (string.IsNullOrWhiteSpace(harvestCycleId) || string.IsNullOrWhiteSpace(plantName))
            return new("Error", "A harvest cycle ID and plant name are required.");
        if (desiredNumberOfPlants is <= 0 || notes?.Length > 1000)
            return new("Error", "Quantity must be positive and notes cannot exceed 1,000 characters.");

        var method = plantingMethod?.Trim().ToUpperInvariant() switch
        {
            "INDOORS" => PlantingMethodEnum.SeedIndoors,
            "DIRECT SOW" => PlantingMethodEnum.DirectSeed,
            "TRANSPLANT" => PlantingMethodEnum.Transplanting,
            _ => PlantingMethodEnum.Unspecified
        };
        var season = harvestSeason?.Trim().ToUpperInvariant() switch
        {
            "SPRING" => HarvestSeasonEnum.Spring,
            "EARLY SUMMER" => HarvestSeasonEnum.EarlySummer,
            "SUMMER" => HarvestSeasonEnum.Summer,
            "FALL" => HarvestSeasonEnum.Fall,
            "LATE FALL" => HarvestSeasonEnum.LateFall,
            _ => HarvestSeasonEnum.Unspecified
        };
        if (method == PlantingMethodEnum.Unspecified || season == HarvestSeasonEnum.Unspecified)
            return new("Error", "Choose one supported planting method and one harvest season.");

        try
        {
            if (!(await harvest.GetHarvestCycles()).Any(c => c.HarvestCycleId == harvestCycleId))
                return new("Error", "Could not verify the selected garden plan for this user.");

            var plants = (await catalog.GetPlantNamesForPreview(refresh))
                .Where(p => SameName(p.Name, plantName)).ToList();
            if (plants.Count != 1)
                return new("Error", plants.Count == 0 ? "Plant not found. Check the name or add it in GardenLogWeb."
                    : "Multiple catalog plants match. Clarify the plant before continuing.");

            var plant = plants[0];
            var details = await catalog.GetPlantDetails(plant.PlantId, refresh);
            if (details == null || details.Plant.PlantId != plant.PlantId || !SameName(details.Plant.Name, plant.Name))
                return new("Error", "Could not verify the catalog plant. Refresh the preview.");

            var candidates = details.GrowInstructions.Where(g => g.PlantingMethod == method &&
                g.HarvestSeason.HasFlag(season)).ToList();
            if (candidates.Count == 0)
                return new("Error", "No compatible grow instruction. Check the method and season or add one in GardenLogWeb.");
            if (candidates.Any(g => g.HarvestSeason == season))
                candidates.RemoveAll(g => g.HarvestSeason != season);
            if (growInstructionId != null)
                candidates.RemoveAll(g => g.PlantGrowInstructionId != growInstructionId);
            if (candidates.Count != 1)
                return new("Error", candidates.Count == 0 ? "The selected instruction is not a best match."
                    : "Choose a growInstructionId: " + string.Join("; ", candidates.Select(g => $"{g.Name} ({g.PlantGrowInstructionId})")));

            var instruction = candidates[0];
            if (string.IsNullOrWhiteSpace(instruction.PlantGrowInstructionId) || string.IsNullOrWhiteSpace(instruction.Name))
                return new("Error", "The catalog returned an incomplete grow instruction.");
            var planting = new CreatePlantHarvestCycleCommand
            {
                HarvestCycleId = harvestCycleId,
                PlantId = plant.PlantId,
                PlantName = details.Plant.Name,
                PlantGrowthInstructionId = instruction.PlantGrowInstructionId,
                PlantGrowthInstructionName = instruction.Name,
                PlantingMethod = (HarvestMethod)method,
                SpacingInInches = instruction.SpacingInInches,
                PlantsPerFoot = instruction.PlantsPerFoot,
                DesiredNumberOfPlants = desiredNumberOfPlants,
                Notes = notes ?? ""
            };

            if (!string.IsNullOrWhiteSpace(seedSource))
            {
                var vendors = await catalog.GetSeedVendors(userId, refresh);
                var matches = MatchVendors(vendors, seedSource.Trim()).ToList();
                if (matches.Count != 1 || string.IsNullOrWhiteSpace(matches[0].SeedVendorId) || string.IsNullOrWhiteSpace(matches[0].Name))
                    return new("Error", "Seed source did not match exactly one vendor. Supply the vendor name or correct Seed Vendors in GardenLogWeb.");
                planting.SeedVendorId = matches[0].SeedVendorId;
                planting.SeedVendorName = matches[0].Name;
            }

            cancellationToken.ThrowIfCancellationRequested();
            if (!string.IsNullOrWhiteSpace(varietyName))
            {
                var varieties = (await catalog.GetPlantVarieties(plant.PlantId, refresh))
                    .Where(v => SameName(v.Name, varietyName)).ToList();
                if (varieties.Count > 1)
                    return new("Error", "Multiple varieties match this name under the selected plant.");
                if (varieties.Count == 0)
                {
                    planting.PlantVarietyName = varietyName.Trim();
                    if (planting.PlantVarietyName.Length is < 3 or > 50)
                        return new("Error", "A new variety name must be 3-50 characters.");
                    if (string.IsNullOrWhiteSpace(varietyTitle))
                        return new("VarietyMissing", "Ask for a variety title (10-100 characters) and preview again.", planting);
                    var variety = new CreatePlantVarietyCommand
                    {
                        PlantId = plant.PlantId, Name = planting.PlantVarietyName, Title = varietyTitle.Trim()
                    };
                    var validation = new CreatePlantVarietyCommandValidator().Validate(variety);
                    if (!validation.IsValid) return new("Error", validation.ToString());
                    return new("VarietyMissing", "Approve creation of this shared variety and the planting.", planting, variety);
                }
                if (varieties[0].PlantId != plant.PlantId || string.IsNullOrWhiteSpace(varieties[0].PlantVarietyId))
                    return new("Error", "Could not verify the catalog variety under this plant.");
                planting.PlantVarietyId = varieties[0].PlantVarietyId;
                planting.PlantVarietyName = varieties[0].Name;
            }

            var existing = (await harvest.GetPlantHarvestCycles(harvestCycleId, requireSuccess: true))
                .FirstOrDefault(p => p.PlantId == planting.PlantId &&
                    (p.PlantVarietyId ?? "") == (planting.PlantVarietyId ?? "") &&
                    p.PlantGrowthInstructionId == planting.PlantGrowthInstructionId);
            if (existing == null) return new("Ready", "Add planting after approval.", planting);

            if (existing.DesiredNumberOfPlants != desiredNumberOfPlants || (existing.Notes ?? "") != planting.Notes ||
                (existing.SeedVendorId ?? "") != (planting.SeedVendorId ?? ""))
                return new("Error", "Already planned with a different quantity, notes or vendor. Review in GardenLogWeb.",
                    ExistingPlantingId: existing.PlantHarvestCycleId);
            return new("AlreadyPlanned", "Skip this planting.", ExistingPlantingId: existing.PlantHarvestCycleId);
        }
        catch (Exception ex) when (ex is HttpRequestException or JsonException or InvalidOperationException ||
            ex is OperationCanceledException && !cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning(ex, "Planting preview lookup failed");
            return new("Error", "GardenLog lookup failed. Check access and preview again before saving.");
        }
    }

    private static bool SameName(string name, string input) =>
        string.Equals(name.Trim(), input.Trim(), StringComparison.OrdinalIgnoreCase);

    private static IEnumerable<SeedVendorViewModel> MatchVendors(IEnumerable<SeedVendorViewModel> vendors, string source)
    {
        if (!Uri.TryCreate(source, UriKind.Absolute, out var url))
            return vendors.Where(v => SameName(v.Name, source));
        if (url.Scheme is not ("http" or "https") || url.Host.Length == 0) return [];

        static string Host(Uri uri) => uri.IdnHost.StartsWith("www.", StringComparison.OrdinalIgnoreCase)
            ? uri.IdnHost[4..] : uri.IdnHost;

        return vendors.Where(v => Uri.TryCreate(v.WebSiteUrl, UriKind.Absolute, out var website) &&
            website.Scheme is "http" or "https" && string.Equals(Host(website), Host(url), StringComparison.OrdinalIgnoreCase));
    }
}
