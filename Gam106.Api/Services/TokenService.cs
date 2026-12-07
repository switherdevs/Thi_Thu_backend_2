using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Gam106.Api.Auth;
using Gam106.Api.Data;
using Gam106.Api.Data.Entities;
using Microsoft.IdentityModel.Tokens;

namespace Gam106.Api.Services;

public class TokenService(
    IConfiguration config,
    ServerIdentity server,
    AuthCookieProtector cookieProtector)
{
    /// <summary>
    /// Tên cookie xác thực. Không còn là literal (tên cũ) trong mã nguồn —
    /// xem <see cref="AuthCookie"/>; giá trị được dẫn xuất lúc chạy nên định danh
    /// ứng dụng không xuất hiện trong <c>Set-Cookie</c>, DevTools, Swagger hay log.
    /// </summary>
    public static string CookieName => AuthCookie.Name;

    private static readonly TimeSpan Lifetime = TimeSpan.FromHours(8);

    public string CreateToken(Player player, int sessionId)
    {
        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(config["Jwt:Key"]
            ?? throw new InvalidOperationException("Thiếu cấu hình Jwt:Key.")));

        var token = new JwtSecurityToken(
            claims:
            [
                new Claim("sub", player.PlayerId.ToString()),
                new Claim("jti", sessionId.ToString()),
                new Claim("name", player.Username),
                // Dấu nhận dạng tiến trình: token phát hành trước khi restart mang giá trị
                // cũ nên bị từ chối 401 sau khi backend khởi động lại.
                new Claim(ServerIdentity.ClaimType, server.Id)
            ],
            expires: DateTime.UtcNow.Add(Lifetime),
            signingCredentials: new SigningCredentials(key, SecurityAlgorithms.HmacSha256));

        return new JwtSecurityTokenHandler().WriteToken(token);
    }

    public async Task<string> CreateSessionAndTokenAsync(Player player, AppDbContext db)
    {
        var session = new Session
        {
            PlayerId = player.PlayerId,
            CreatedAt = DateTime.UtcNow,
            ExpiresAt = DateTime.UtcNow.Add(Lifetime)
        };
        db.Sessions.Add(session);
        await db.SaveChangesAsync();
        return CreateToken(player, session.SessionId);
    }

    /// <summary>
    /// Ghi token vào cookie HttpOnly. Giá trị được <b>bọc mã hoá</b> bằng
    /// <see cref="AuthCookieProtector"/> nên DevTools chỉ thấy một chuỗi <c>v1.</c> +
    /// base64url không đọc được, không phải JWT.
    /// </summary>
    public void AppendCookie(HttpResponse response, string token) =>
        response.Cookies.Append(CookieName, cookieProtector.Wrap(token), new CookieOptions
        {
            HttpOnly = true,
            SameSite = SameSiteMode.Lax,
            // true on HTTPS; allows plain-HTTP local dev without shipping a
            // cookie that can be sniffed in production.
            Secure = response.HttpContext.Request.IsHttps,
            Path = "/",
            Expires = DateTimeOffset.UtcNow.Add(Lifetime)
        });

    public void ClearCookie(HttpResponse response) =>
        response.Cookies.Delete(CookieName, new CookieOptions { Path = "/" });
}
