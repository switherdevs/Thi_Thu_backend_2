using Gam106.Api.Common;
using Gam106.Api.Contracts;
using Gam106.Api.Data;
using Gam106.Api.Data.Entities;
using Microsoft.EntityFrameworkCore;

namespace Gam106.Api.Services;

public class AdminService(AppDbContext db)
{
    public async Task<PageResult<AdminPlayerDto>> ListPlayersAsync(int page, int pageSize, string? search)
    {
        (page, pageSize) = Paging.Normalise(page, pageSize);

        var query = db.Players.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            query = query.Where(p => p.Username.Contains(term));
        }

        var totalItems = await query.CountAsync();
        var items = await query
            .OrderBy(p => p.PlayerId)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(p => new AdminPlayerDto(
                p.PlayerId, p.Username, p.DisplayName, p.Gold, p.Role, p.IsLocked,
                db.GuildMembers.Where(m => m.PlayerId == p.PlayerId)
                    .Select(m => m.Guild!.GuildName).FirstOrDefault()))
            .ToListAsync();

        var totalPages = (int)Math.Ceiling(totalItems / (double)pageSize);
        return new PageResult<AdminPlayerDto>(items, totalItems, totalPages, page, pageSize);
    }

    public async Task LockAsync(int playerId, bool locked)
    {
        var target = await db.Players.FirstOrDefaultAsync(p => p.PlayerId == playerId)
            ?? throw ApiException.NotFound("Không tìm thấy người chơi.");

        if (target.Role == Roles.Admin)
            throw ApiException.Conflict("Không thể khóa hoặc mở khóa tài khoản Admin.");

        target.IsLocked = locked;

        if (locked)
        {
            var now = DateTime.UtcNow;
            var sessions = await db.Sessions
                .Where(s => s.PlayerId == playerId && s.RevokedAt == null)
                .ToListAsync();
            foreach (var s in sessions) s.RevokedAt = now;
        }

        await db.SaveChangesAsync();
    }
}
