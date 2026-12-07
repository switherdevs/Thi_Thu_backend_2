using Gam106.Api.Common;
using Gam106.Api.Data;
using Gam106.Api.Data.Entities;
using Microsoft.EntityFrameworkCore;

namespace Gam106.Api.Auth;

/// <summary>
/// Loads the session and player from the DB for every authenticated request.
/// Session revoked/expired -> 401, locked account -> 403.
/// <para>
/// Token phát hành bởi một tiến trình server trước đó (sau khi backend restart) mang
/// claim <c>srv</c> khác với <see cref="ServerIdentity.Id"/> hiện tại nên bị từ chối
/// 401 — phiên không thể sống sót qua lần khởi động lại.
/// </para>
/// </summary>
public class PlayerContextMiddleware(RequestDelegate next)
{
    public async Task InvokeAsync(
        HttpContext context,
        AppDbContext db,
        CurrentUser currentUser,
        ServerIdentity server)
    {
        if (context.User.Identity?.IsAuthenticated == true)
        {
            var sub = context.User.FindFirst("sub")?.Value;
            var jti = context.User.FindFirst("jti")?.Value;

            if (!int.TryParse(sub, out var playerId) || !int.TryParse(jti, out var sessionId))
                throw ApiException.Unauthorized("Phiên đăng nhập không hợp lệ.");

            // Token phát hành trước lần khởi động backend hiện tại -> vô hiệu.
            var tokenServer = context.User.FindFirst(ServerIdentity.ClaimType)?.Value;
            if (!string.Equals(tokenServer, server.Id, StringComparison.Ordinal))
                throw ApiException.Unauthorized("Phiên đăng nhập đã hết hiệu lực.");

            var session = await db.Sessions.AsNoTracking()
                .FirstOrDefaultAsync(s => s.SessionId == sessionId && s.PlayerId == playerId);

            if (session is null || session.RevokedAt is not null || session.ExpiresAt <= DateTime.UtcNow)
                throw ApiException.Unauthorized("Phiên đăng nhập đã hết hiệu lực.");

            var player = await db.Players.AsNoTracking().FirstOrDefaultAsync(p => p.PlayerId == playerId)
                ?? throw ApiException.Unauthorized("Phiên đăng nhập không hợp lệ.");

            if (player.IsLocked) throw ApiException.Forbidden("Tài khoản đã bị khóa.");

            currentUser.Player = player;
        }

        await next(context);
    }
}
