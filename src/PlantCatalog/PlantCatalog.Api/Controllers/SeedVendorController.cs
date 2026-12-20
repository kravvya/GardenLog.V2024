using GardenLog.SharedInfrastructure.Extensions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PlantCatalog.Contract.Base;

namespace PlantCatalog.Api.Controllers;

[ApiController, Authorize]
[ProducesResponseType(StatusCodes.Status401Unauthorized)]
public sealed class SeedVendorController(ISeedVendorQueryHandler queries, ISeedVendorCommandHandler commands) : ControllerBase
{
    [HttpGet(Routes.SeedVendors)]
    public async Task<ActionResult<IEnumerable<SeedVendorViewModel>>> List(CancellationToken ct)
    {
        return Ok(await queries.List(User.GetUserProfileId(Request.Headers), ct));
    }

    [HttpGet(Routes.GetSeedVendorById)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<SeedVendorViewModel>> Get(string id, CancellationToken ct)
    {
        var vendor = await queries.Get(User.GetUserProfileId(Request.Headers), id, ct);
        return vendor == null ? NotFound() : Ok(vendor);
    }

    [HttpPost(Routes.SeedVendors)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public Task<ActionResult<string>> Create(CreateSeedVendorCommand command, CancellationToken ct) =>
        Save(null, command, ct);

    [HttpPut(Routes.GetSeedVendorById)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public Task<ActionResult<string>> Update(string id, UpdateSeedVendorCommand command, CancellationToken ct) =>
        Save(id, command, ct);

    private async Task<ActionResult<string>> Save(string? id, SeedVendorBase command, CancellationToken ct)
    {
        try
        {
            var savedId = await commands.Save(User.GetUserProfileId(Request.Headers), id, command, ct);
            return savedId == null ? NotFound() : Ok(savedId);
        }
        catch (ArgumentException ex)
        {
            ModelState.AddModelError(ex.ParamName!, ex.Message);
            return BadRequest(ModelState);
        }
    }
}
