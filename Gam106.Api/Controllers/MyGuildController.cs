using Gam106.Api.Auth;
using Gam106.Api.Contracts;
using Gam106.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Gam106.Api.Controllers;

[ApiController]
[Route("api/guilds/my")]
[Authorize(Policy = Policies.GuildMember)]
public class MyGuildController(GuildService guilds) : ControllerBase
{
    [HttpGet("members")]
    public async Task<ActionResult<List<GuildMemberDto>>> Members([FromServices] CurrentUser currentUser) =>
        Ok(await guilds.MyMembersAsync(currentUser.Player!));

    [HttpPost("contribute")]
    public async Task<ActionResult<ContributeResultDto>> Contribute(
        [FromBody] ContributeRequest req,
        [FromServices] CurrentUser currentUser) =>
        Ok(await guilds.ContributeAsync(currentUser.Player!, req));

    [HttpPost("leave")]
    public async Task<IActionResult> Leave([FromServices] CurrentUser currentUser)
    {
        await guilds.LeaveAsync(currentUser.Player!);
        return NoContent();
    }

    [HttpGet("join-requests")]
    [Authorize(Policy = Policies.GuildOfficer)]
    public async Task<ActionResult<List<GuildJoinRequestDto>>> JoinRequests([FromServices] CurrentUser currentUser) =>
        Ok(await guilds.GuildJoinRequestsAsync(currentUser.Player!));

    [HttpPost("join-requests/{requestId:int}/approve")]
    [Authorize(Policy = Policies.GuildOfficer)]
    public async Task<IActionResult> Approve(int requestId, [FromServices] CurrentUser currentUser)
    {
        await guilds.ApproveAsync(currentUser.Player!, requestId);
        return NoContent();
    }

    [HttpPost("join-requests/{requestId:int}/reject")]
    [Authorize(Policy = Policies.GuildOfficer)]
    public async Task<IActionResult> Reject(int requestId, [FromServices] CurrentUser currentUser)
    {
        await guilds.RejectAsync(currentUser.Player!, requestId);
        return NoContent();
    }

    [HttpDelete("members/{playerId:int}")]
    [Authorize(Policy = Policies.GuildOfficer)]
    public async Task<IActionResult> Kick(int playerId, [FromServices] CurrentUser currentUser)
    {
        await guilds.KickAsync(currentUser.Player!, playerId);
        return NoContent();
    }

    [HttpPut]
    [Authorize(Policy = Policies.GuildLeader)]
    public async Task<IActionResult> Update([FromBody] UpdateGuildRequest req, [FromServices] CurrentUser currentUser)
    {
        await guilds.UpdateAsync(currentUser.Player!, req);
        return NoContent();
    }

    [HttpPost("members/{playerId:int}/promote")]
    [Authorize(Policy = Policies.GuildLeader)]
    public async Task<IActionResult> Promote(int playerId, [FromServices] CurrentUser currentUser)
    {
        await guilds.PromoteAsync(currentUser.Player!, playerId);
        return NoContent();
    }

    [HttpPost("members/{playerId:int}/demote")]
    [Authorize(Policy = Policies.GuildLeader)]
    public async Task<IActionResult> Demote(int playerId, [FromServices] CurrentUser currentUser)
    {
        await guilds.DemoteAsync(currentUser.Player!, playerId);
        return NoContent();
    }

    [HttpPost("transfer-leader")]
    [Authorize(Policy = Policies.GuildLeader)]
    public async Task<IActionResult> TransferLeader(
        [FromBody] TransferLeaderRequest req,
        [FromServices] CurrentUser currentUser)
    {
        await guilds.TransferLeaderAsync(currentUser.Player!, req);
        return NoContent();
    }

    [HttpDelete]
    [Authorize(Policy = Policies.GuildLeader)]
    public async Task<IActionResult> Disband([FromServices] CurrentUser currentUser)
    {
        await guilds.DisbandAsync(currentUser.Player!);
        return NoContent();
    }
}
