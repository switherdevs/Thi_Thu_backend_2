using System.Text.RegularExpressions;
using Gam106.Api.Common;
using Gam106.Api.Contracts;
using Gam106.Api.Data;
using Gam106.Api.Data.Entities;
using Microsoft.EntityFrameworkCore;

namespace Gam106.Api.Services;

public partial class AuthService(AppDbContext db, TokenService tokens)
{
    [GeneratedRegex("^[A-Za-z0-9]{4,20}$")]
    private static partial Regex UsernamePattern();

    /// <summary>
    /// Real PBKDF2 hash used as a decoy when the username does not exist, so login
    /// spends the same work either way and response timing cannot enumerate accounts.
    /// </summary>
    private static readonly string DummyHash = PasswordHasher.Hash("dummy-password-for-timing-safety");

    public async Task<ProfileDto> RegisterAsync(RegisterRequest req)
    {
        var username = (req.Username ?? "").Trim();
        var password = req.Password ?? "";
        var displayName = (req.DisplayName ?? "").Trim();

        if (!UsernamePattern().IsMatch(username))
            throw ApiException.BadRequest(
                "Username phải dài 4–20 ký tự, chỉ gồm chữ cái không dấu và chữ số.");
        if (password.Length < 6)
            throw ApiException.BadRequest("Mật khẩu phải có ít nhất 6 ký tự.");
        if (password.Length > 100)
            throw ApiException.BadRequest("Mật khẩu tối đa 100 ký tự.");
        if (displayName.Length == 0)
            throw ApiException.BadRequest("DisplayName không được để trống.");
        if (displayName.Length > 50)
            throw ApiException.BadRequest("DisplayName tối đa 50 ký tự.");

        if (await db.Players.AnyAsync(p => p.Username == username))
            throw ApiException.Conflict("Username đã tồn tại.");

        var player = new Player
        {
            Username = username,
            DisplayName = displayName,
            PasswordHash = PasswordHasher.Hash(password),
            Gold = 1000,
            Role = Roles.Player,
            IsLocked = false
        };
        db.Players.Add(player);
        await db.SaveChangesAsync();

        return new ProfileDto(player.Username, player.DisplayName, player.Gold, player.Role, null, null, null);
    }

    public async Task<(ProfileDto profile, string token)> LoginAsync(LoginRequest req)
    {
        var username = (req.Username ?? "").Trim();
        var player = await db.Players.FirstOrDefaultAsync(p => p.Username == username);

        // Always run one hash verification so a missing username cannot be told
        // apart from a wrong password by response timing.
        var passwordOk = PasswordHasher.Verify(req.Password ?? "", player?.PasswordHash ?? DummyHash);
        if (player is null || !passwordOk)
            throw ApiException.Unauthorized("Tên đăng nhập hoặc mật khẩu không đúng.");
        if (player.IsLocked)
            throw ApiException.Forbidden("Tài khoản đã bị khóa.");

        var token = await tokens.CreateSessionAndTokenAsync(player, db);
        return (await BuildProfileAsync(player), token);
    }

    public async Task<ProfileDto> GetProfileAsync(Player player) => await BuildProfileAsync(player);

    public async Task LogoutAsync(int playerId) => await RevokeAllSessionsAsync(playerId);

    public async Task ChangePasswordAsync(Player player, ChangePasswordRequest req)
    {
        var current = req.CurrentPassword ?? "";
        var next = req.NewPassword ?? "";

        if (!PasswordHasher.Verify(current, player.PasswordHash))
            throw ApiException.BadRequest("Mật khẩu hiện tại không đúng.");
        if (next.Length < 6)
            throw ApiException.BadRequest("Mật khẩu mới phải có ít nhất 6 ký tự.");
        if (next == current)
            throw ApiException.BadRequest("Mật khẩu mới phải khác mật khẩu cũ.");

        var entity = await db.Players.FirstAsync(p => p.PlayerId == player.PlayerId);
        entity.PasswordHash = PasswordHasher.Hash(next);
        await RevokeAllSessionsAsync(player.PlayerId, save: false);
        await db.SaveChangesAsync();
    }

    private async Task RevokeAllSessionsAsync(int playerId, bool save = true)
    {
        var sessions = await db.Sessions
            .Where(s => s.PlayerId == playerId && s.RevokedAt == null)
            .ToListAsync();

        foreach (var s in sessions) s.RevokedAt = DateTime.UtcNow;
        if (save) await db.SaveChangesAsync();
    }

    private async Task<ProfileDto> BuildProfileAsync(Player player)
    {
        var membership = await db.GuildMembers.AsNoTracking()
            .Where(m => m.PlayerId == player.PlayerId)
            .Select(m => new { m.Rank, m.ContributedGold, m.Guild!.GuildName })
            .FirstOrDefaultAsync();

        return new ProfileDto(
            player.Username,
            player.DisplayName,
            player.Gold,
            player.Role,
            membership?.GuildName,
            membership?.Rank,
            membership?.ContributedGold);
    }
}
