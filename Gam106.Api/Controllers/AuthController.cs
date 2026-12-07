using Gam106.Api.Auth;
using Gam106.Api.Contracts;
using Gam106.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Gam106.Api.Controllers;

[ApiController]
[Route("api/auth")]
public class AuthController(AuthService auth, TokenService tokens) : ControllerBase
{
    [HttpPost("register")]
    [AllowAnonymous]
    public async Task<ActionResult<ProfileDto>> Register([FromBody] RegisterRequest req)
    {
        var profile = await auth.RegisterAsync(req);
        return StatusCode(StatusCodes.Status201Created, profile);
    }

    [HttpPost("login")]
    [AllowAnonymous]
    public async Task<ActionResult<ProfileDto>> Login([FromBody] LoginRequest req)
    {
        var (profile, token) = await auth.LoginAsync(req);
        tokens.AppendCookie(Response, token);
        return Ok(profile);
    }

    [HttpPost("logout")]
    [Authorize]
    public async Task<IActionResult> Logout([FromServices] CurrentUser currentUser)
    {
        await auth.LogoutAsync(currentUser.Player!.PlayerId);
        tokens.ClearCookie(Response);
        return NoContent();
    }
}
