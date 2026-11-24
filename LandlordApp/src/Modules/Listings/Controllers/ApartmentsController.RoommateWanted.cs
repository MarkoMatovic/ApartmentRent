using System.Security.Claims;
using Lander.Helpers;
using Lander.src.Modules.Listings.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Lander.src.Modules.Listings.Controllers;

public sealed class RoommateWantedInputDto
{
    public bool IsLookingForRoommate { get; set; }
}

public partial class ApartmentsController
{
    /// <summary>
    /// The "a roommate is wanted here" notice for the landlord or a tenant who lives there, also while the
    /// listing is not published, so they can manage it from the tenancy page.
    /// </summary>
    [HttpGet(ApiActionsV1.RoommateWanted, Name = "Get" + nameof(ApiActionsV1.RoommateWanted))]
    [Authorize]
    public async Task<ActionResult<RoommateWantedDto>> GetRoommateWanted([FromRoute] int id)
    {
        if (!int.TryParse(User.FindFirstValue("userId"), out var userId)) return Unauthorized();
        var service = HttpContext.RequestServices.GetRequiredService<IRoommateWantedService>();
        return Ok(await service.GetAsync(userId, id));
    }

    /// <summary>
    /// Puts up or takes down the "a roommate is wanted here" notice. The landlord can, and so can a tenant
    /// who lives in the apartment now.
    /// </summary>
    [HttpPut(ApiActionsV1.RoommateWanted, Name = nameof(ApiActionsV1.RoommateWanted))]
    [Authorize]
    public async Task<ActionResult<RoommateWantedDto>> SetRoommateWanted(
        [FromRoute] int id, [FromBody] RoommateWantedInputDto input)
    {
        if (!int.TryParse(User.FindFirstValue("userId"), out var userId)) return Unauthorized();
        var service = HttpContext.RequestServices.GetRequiredService<IRoommateWantedService>();
        return Ok(await service.SetAsync(userId, id, input.IsLookingForRoommate));
    }
}
