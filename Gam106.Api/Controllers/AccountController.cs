using Gam106.Api.Auth;
using Gam106.Api.Contracts;
using Gam106.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Gam106.Api.Controllers;

[ApiController]
[Route("api/account")]
[Authorize]
public class AccountController(AuthService auth, TokenService tokens) : ControllerBase
{
    [HttpGet("profile")]
    public async Task<ActionResult<ProfileDto>> Profile([FromServices] CurrentUser currentUser) =>
        Ok(await auth.GetProfileAsync(currentUser.Player!));

    [HttpPost("change-password")]
    public async Task<IActionResult> ChangePassword(
        [FromBody] ChangePasswordRequest req,
        [FromServices] CurrentUser currentUser)
    {
        await auth.ChangePasswordAsync(currentUser.Player!, req);
        tokens.ClearCookie(Response);
        return NoContent();
    }
}
