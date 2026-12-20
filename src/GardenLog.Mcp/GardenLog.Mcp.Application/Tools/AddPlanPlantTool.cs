using System.ComponentModel;
using System.Text.Json;
using GardenLog.Mcp.Application.Services;
using GardenLog.Mcp.Infrastructure.ApiClients;
using GardenLog.SharedInfrastructure.Extensions;
using ModelContextProtocol.Server;
using PlantCatalog.Contract.Commands;
using PlantCatalog.Contract.Validators;
using PlantHarvest.Contract.Commands;
using PlantHarvest.Contract.Enum;

namespace GardenLog.Mcp.Application.Tools;

public sealed record AddPlanPlantResult(string Status, string Message,
    string? PlantVarietyId = null, string? PlantHarvestCycleId = null);

[McpServerToolType]
public class AddPlanPlantTool(IPlantCatalogApiClient catalog, IPlantHarvestApiClient harvest,
    IUserContextAccessor user, ILogger<AddPlanPlantTool> logger)
{
    [McpServerTool(Name = "add_plan_plant", ReadOnly = false, Destructive = false, Idempotent = false, UseStructuredContent = true)]
    [Description("Write one explicitly approved preview to the selected garden plan. Only supply newVariety for approved shared variety creation. Never automatically retry a write.")]
    public async Task<AddPlanPlantResult> ExecuteAsync(
        [Description("Resolved planting from preview_plan_plant. Keep the approved harvestCycleId.")] CreatePlantHarvestCycleCommand planting,
        [Description("Approved new variety from preview, omitted when reusing a variety.")] CreatePlantVarietyCommand? newVariety = null,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(user.GetUserId()) || string.IsNullOrWhiteSpace(user.GetJwtToken()))
            return new("Error", "Sign in to GardenLog before adding a planting.");

        var validation = new CreatePlantHarvestCycleCommandValidator().Validate(planting);
        if (!validation.IsValid) return new("Error", validation.ToString());
        if (string.IsNullOrWhiteSpace(planting.PlantName) || string.IsNullOrWhiteSpace(planting.PlantGrowthInstructionId) ||
            string.IsNullOrWhiteSpace(planting.PlantGrowthInstructionName) || planting.DesiredNumberOfPlants is <= 0 ||
            !Enum.IsDefined(planting.PlantingMethod) || planting.PlantingMethod == PlantingMethodEnum.Unspecified)
            return new("Error", "Preview the plant, grow instruction, method and quantity before saving.");
        if (planting.SeedingDate != null || planting.GerminationDate != null || planting.TransplantDate != null ||
            planting.FirstHarvestDate != null || planting.LastHarvestDate != null || planting.NumberOfSeeds != null ||
            planting.NumberOfTransplants != null || planting.GerminationRate != null || planting.TotalItems != null ||
            planting.TotalWeightInPounds != null)
            return new("Error", "This tool adds planned plantings only, not recorded activity.");
        if (string.IsNullOrWhiteSpace(planting.SeedVendorId) != string.IsNullOrWhiteSpace(planting.SeedVendorName))
            return new("Error", "Use the seed vendor ID and name together from preview.");

        if (newVariety == null)
        {
            if (string.IsNullOrWhiteSpace(planting.PlantVarietyId) != string.IsNullOrWhiteSpace(planting.PlantVarietyName))
                return new("Error", "Supply the approved new variety or an existing variety ID and name.");
        }
        else
        {
            if (!string.IsNullOrWhiteSpace(planting.PlantVarietyId) || newVariety.PlantId != planting.PlantId ||
                newVariety.Name != planting.PlantVarietyName)
                return new("Error", "The new variety must match the previewed plant and variety name and have no existing ID.");
            var varietyValidation = new CreatePlantVarietyCommandValidator().Validate(newVariety);
            if (!varietyValidation.IsValid) return new("Error", varietyValidation.ToString());
        }

        var varietyId = planting.PlantVarietyId;
        var step = newVariety == null ? "planting" : "variety";
        try
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (newVariety != null)
            {
                var created = await catalog.CreatePlantVariety(newVariety);
                if (!created.IsSuccess || string.IsNullOrWhiteSpace(created.Response))
                    return new("Error", Failure(step, created));
                varietyId = created.Response;
                step = "planting";
            }

            if (cancellationToken.IsCancellationRequested)
                return new("Error", "Stopped before planting.", varietyId);
            var saved = await harvest.CreatePlantHarvestCycle(planting with { PlantVarietyId = varietyId });
            if (!saved.IsSuccess || string.IsNullOrWhiteSpace(saved.Response))
                return new("Error", Failure(step, saved), varietyId);

            return new("Saved", "Planting saved.", varietyId, saved.Response);
        }
        catch (Exception ex) when (ex is HttpRequestException or JsonException or OperationCanceledException)
        {
            logger.LogWarning(ex, "Unable to confirm {Step} creation", step);
            return new("Error", $"Could not confirm {step} creation. Check GardenLog before retrying.", varietyId);
        }
    }

    private static string Failure(string step, ApiResponse response)
    {
        if (response.IsSuccess) return $"No ID returned for {step}. Check GardenLog before retrying.";
        var errors = response.ValidationProblems?.SelectMany(pair => pair.Value.Select(message => $"{pair.Key}: {message}"));
        return $"Could not save {step} ({(int)response.StatusCode} {response.StatusCode}). " + string.Join("; ", errors ?? []);
    }
}
