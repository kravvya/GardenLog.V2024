namespace GardenLogWeb.Services;

public interface ISeedVendorService
{
    Task<List<SeedVendorModel>?> List();
    Task<ApiResponse> Save(SeedVendorModel vendor);
}

public sealed class SeedVendorService(IHttpClientFactory factory, IGardenLogToastService toast,
    ILogger<SeedVendorService> logger) : ISeedVendorService
{
    public async Task<List<SeedVendorModel>?> List()
    {
        using var client = factory.CreateClient(GlobalConstants.PLANTCATALOG_API);
        try
        {
            var result = await client.ApiGetAsync<List<SeedVendorModel>>(Routes.SeedVendors, logger);
            if (result.Response != null) return result.Response;
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException)
        {
            logger.LogError(ex, "Unable to load seed vendors");
        }
        toast.ShowToast("Unable to load seed vendors. Please try again.", GardenLogToastLevel.Error);
        return null;
    }

    public async Task<ApiResponse> Save(SeedVendorModel vendor)
    {
        using var client = factory.CreateClient(GlobalConstants.PLANTCATALOG_API);
        vendor.Name = vendor.Name.Trim();
        vendor.WebSiteUrl = vendor.WebSiteUrl?.Trim();
        ApiResponse response;
        try
        {
            if (string.IsNullOrEmpty(vendor.SeedVendorId))
            {
                var result = await client.ApiPostAsync(Routes.SeedVendors, vendor);
                if (result.IsSuccess) vendor.SeedVendorId = result.Response!;
                response = result;
            }
            else
            {
                response = await client.ApiPutAsync(Routes.GetSeedVendorById.Replace("{id}", vendor.SeedVendorId), vendor);
            }
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException)
        {
            logger.LogError(ex, "Unable to save seed vendor");
            response = new ApiResponse { ErrorMessage = "Unable to save seed vendor." };
        }
        if (!response.IsSuccess && response.ValidationProblems == null)
            toast.ShowToast("Unable to save seed vendor. Please try again.", GardenLogToastLevel.Error);
        return response;
    }
}
