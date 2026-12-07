using Gam106.Api.Common;
using Gam106.Api.Data;
using Gam106.Api.Data.Entities;
using Microsoft.EntityFrameworkCore;

namespace Gam106.Api.Auth;

/// <summary>
/// Loads the session and player from the DB for every authenticated request.
/// Session revoked/expired -> 401, locked account -> 403.
/// </summary>
public class PlayerContextMiddleware(RequestDelegate next)
{
    public async Task InvokeAsync(HttpContext context, AppDbContext db, CurrentUser currentUser)
    {
        if (context.User.Identity?.IsAuthenticated == true)
        {
            var sub = context.User.FindFirst("sub")?.Value;
            var jti = context.User.FindFirst("jti")?.Value;

            if (!int.TryParse(sub, out var playerId) || !int.TryParse(jti, out var sessionId))
                throw ApiException.Unauthorized("Phiên đăng nhập không hợp lệ.");

            var session = await db.Sessions.AsNoTracking()
                .FirstOrDefaultAsync(s => s.SessionId == sessionId && s.PlayerId == playerId);

            if (session is null || session.RevokedAt is not null || session.ExpiresAt <= DateTime.UtcNow)
                throw ApiException.Unauthorized("Phiên đăng nhập đã hết hiệu lực.");

            var player = await db.Players.AsNoTracking().FirstOrDefaultAsync(p => p.PlayerId == playerId)
                ?? throw ApiException.Unauthorized("Phiên đăng nhập không hợp lệ.");

            if (player.IsLocked) throw ApiException.Forbidden("Tài khoản đã bị khóa.");

            currentUser.Player = player;
            currentUser.SessionId = sessionId;
        }

        await next(context);
    }
}
