using Gam106.Api.Auth;
using Gam106.Api.Common;
using Gam106.Api.Contracts;
using Gam106.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Gam106.Api.Controllers;

[ApiController]
[Route("api/guilds")]
[Authorize]
public class GuildsController(GuildService guilds) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<PageResult<GuildListItemDto>>> List(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = Paging.DefaultPageSize,
        [FromQuery] string? search = null) =>
        Ok(await guilds.ListAsync(page, pageSize, search));

    [HttpPost]
    public async Task<ActionResult<GuildDetailDto>> Create(
        [FromBody] CreateGuildRequest req,
        [FromServices] CurrentUser currentUser)
    {
        var guild = await guilds.CreateAsync(currentUser.Player!, req);
        return StatusCode(StatusCodes.Status201Created, guild);
    }

    [HttpPost("{guildId:int}/join-requests")]
    public async Task<ActionResult<JoinRequestDto>> CreateJoinRequest(
        int guildId,
        [FromServices] CurrentUser currentUser)
    {
        var request = await guilds.CreateJoinRequestAsync(currentUser.Player!, guildId);
        return StatusCode(StatusCodes.Status201Created, request);
    }
}
