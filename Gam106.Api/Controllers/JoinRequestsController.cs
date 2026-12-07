using Gam106.Api.Auth;
using Gam106.Api.Contracts;
using Gam106.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Gam106.Api.Controllers;

[ApiController]
[Route("api/join-requests")]
[Authorize]
public class JoinRequestsController(GuildService guilds) : ControllerBase
{
    [HttpGet("mine")]
    public async Task<ActionResult<List<JoinRequestDto>>> Mine([FromServices] CurrentUser currentUser) =>
        Ok(await guilds.MyRequestsAsync(currentUser.Player!));

    [HttpDelete("{requestId:int}")]
    public async Task<IActionResult> Cancel(int requestId, [FromServices] CurrentUser currentUser)
    {
        await guilds.CancelRequestAsync(currentUser.Player!, requestId);
        return NoContent();
    }
}
