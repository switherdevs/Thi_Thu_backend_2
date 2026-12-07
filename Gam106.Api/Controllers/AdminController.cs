using Gam106.Api.Auth;
using Gam106.Api.Common;
using Gam106.Api.Contracts;
using Gam106.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Gam106.Api.Controllers;

[ApiController]
[Route("api/admin")]
[Authorize(Policy = Policies.Admin)]
public class AdminController(AdminService admin) : ControllerBase
{
    [HttpGet("players")]
    public async Task<ActionResult<PageResult<AdminPlayerDto>>> Players(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = Paging.DefaultPageSize,
        [FromQuery] string? search = null) =>
        Ok(await admin.ListPlayersAsync(page, pageSize, search));

    [HttpPost("players/{playerId:int}/lock")]
    public async Task<IActionResult> Lock(int playerId)
    {
        await admin.LockAsync(playerId, true);
        return NoContent();
    }

    [HttpPost("players/{playerId:int}/unlock")]
    public async Task<IActionResult> Unlock(int playerId)
    {
        await admin.LockAsync(playerId, false);
        return NoContent();
    }
}
