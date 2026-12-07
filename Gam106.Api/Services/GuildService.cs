using Gam106.Api.Common;
using Gam106.Api.Contracts;
using Gam106.Api.Data;
using Gam106.Api.Data.Entities;
using Microsoft.EntityFrameworkCore;

namespace Gam106.Api.Services;

public class GuildService(AppDbContext db)
{
    public const int CreateCost = 500;
    public const int DefaultMaxMembers = 10;
    public const int MinMaxMembers = 10;
    public const int MaxMaxMembers = 50;
    public const int MaxOfficers = 3;

    public async Task<PageResult<GuildListItemDto>> ListAsync(int page, int pageSize, string? search)
    {
        (page, pageSize) = Paging.Normalise(page, pageSize);

        var query = db.Guilds.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            query = query.Where(g => g.GuildName.Contains(term));
        }

        var totalItems = await query.CountAsync();
        var items = await query
            .OrderBy(g => g.GuildName)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(g => new GuildListItemDto(
                g.GuildName,
                db.GuildMembers.Where(m => m.GuildId == g.GuildId && m.Rank == Ranks.Leader)
                    .Select(m => m.Player.DisplayName).FirstOrDefault(),
                g.Members.Count,
                g.MaxMembers,
                g.Treasury))
            .ToListAsync();

        var totalPages = (int)Math.Ceiling(totalItems / (double)pageSize);
        return new PageResult<GuildListItemDto>(items, totalItems, totalPages, page, pageSize);
    }

    public async Task<GuildDetailDto> CreateAsync(Player player, CreateGuildRequest req)
    {
        if (player.Role == Roles.Admin)
            throw ApiException.Forbidden("Admin không được tạo bang.");

        var name = (req.GuildName ?? "").Trim();
        if (name.Length == 0)
            throw ApiException.BadRequest("Tên bang không được để trống.");
        if (name.Length > 50)
            throw ApiException.BadRequest("Tên bang tối đa 50 ký tự.");

        await using var tx = await db.Database.BeginTransactionAsync();

        var actor = await db.Players.FirstAsync(p => p.PlayerId == player.PlayerId);

        if (await db.GuildMembers.AnyAsync(m => m.PlayerId == actor.PlayerId))
            throw ApiException.Conflict("Bạn đã có bang.");
        if (await db.Guilds.AnyAsync(g => g.GuildName == name))
            throw ApiException.Conflict("Tên bang đã tồn tại.");
        if (actor.Gold < CreateCost)
            throw ApiException.Conflict($"Không đủ Gold để tạo bang (cần {CreateCost}).");

        actor.Gold -= CreateCost;

        var guild = new Guild
        {
            GuildName = name,
            MaxMembers = DefaultMaxMembers,
            Treasury = 0,
            CreatedAt = DateTime.UtcNow
        };
        db.Guilds.Add(guild);
        await db.SaveChangesAsync();

        db.GuildMembers.Add(new GuildMember
        {
            PlayerId = actor.PlayerId,
            GuildId = guild.GuildId,
            Rank = Ranks.Leader,
            ContributedGold = 0,
            JoinedAt = DateTime.UtcNow
        });
        await db.SaveChangesAsync();
        await tx.CommitAsync();

        return new GuildDetailDto(guild.GuildId, guild.GuildName, guild.MaxMembers, guild.Treasury, guild.CreatedAt);
    }

    public async Task<JoinRequestDto> CreateJoinRequestAsync(Player player, int guildId)
    {
        if (player.Role == Roles.Admin)
            throw ApiException.Forbidden("Admin không được tham gia bang.");

        var guild = await db.Guilds.AsNoTracking().FirstOrDefaultAsync(g => g.GuildId == guildId)
            ?? throw ApiException.NotFound("Không tìm thấy bang.");

        if (await db.GuildMembers.AnyAsync(m => m.PlayerId == player.PlayerId))
            throw ApiException.Conflict("Bạn đã có bang.");
        if (await db.GuildMembers.CountAsync(m => m.GuildId == guildId) >= guild.MaxMembers)
            throw ApiException.Conflict("Bang đã đủ người.");
        if (await db.JoinRequests.AnyAsync(r => r.PlayerId == player.PlayerId
                && r.GuildId == guildId && r.Status == RequestStatus.Pending))
            throw ApiException.Conflict("Bạn đã có đơn chờ duyệt vào bang này.");

        var request = new JoinRequest
        {
            PlayerId = player.PlayerId,
            GuildId = guildId,
            Status = RequestStatus.Pending,
            CreatedAt = DateTime.UtcNow
        };
        db.JoinRequests.Add(request);
        await db.SaveChangesAsync();

        return new JoinRequestDto(request.RequestId, guildId, guild.GuildName, request.Status, request.CreatedAt, null);
    }

    public async Task<List<JoinRequestDto>> MyRequestsAsync(Player player) =>
        await db.JoinRequests.AsNoTracking()
            .Where(r => r.PlayerId == player.PlayerId)
            .OrderByDescending(r => r.CreatedAt)
            .Select(r => new JoinRequestDto(
                r.RequestId, r.GuildId, r.Guild != null ? r.Guild.GuildName : null,
                r.Status, r.CreatedAt, r.HandledAt))
            .ToListAsync();

    public async Task CancelRequestAsync(Player player, int requestId)
    {
        var request = await db.JoinRequests
            .FirstOrDefaultAsync(r => r.RequestId == requestId && r.PlayerId == player.PlayerId)
            ?? throw ApiException.NotFound("Không tìm thấy đơn xin gia nhập.");

        if (request.Status != RequestStatus.Pending)
            throw ApiException.Conflict("Chỉ có thể huỷ đơn đang chờ duyệt.");

        request.Status = RequestStatus.Cancelled;
        request.HandledAt = DateTime.UtcNow;
        await db.SaveChangesAsync();
    }

    public async Task<List<GuildMemberDto>> MyMembersAsync(Player player)
    {
        var guildId = await RequireMembershipAsync(player);

        var members = await db.GuildMembers.AsNoTracking()
            .Where(m => m.GuildId == guildId)
            .Select(m => new GuildMemberDto(
                m.PlayerId, m.Player.Username, m.Player.DisplayName,
                m.Rank, m.ContributedGold, m.JoinedAt))
            .ToListAsync();

        return members
            .OrderBy(m => RankOrder(m.Rank))
            .ThenByDescending(m => m.ContributedGold)
            .ToList();
    }

    public async Task<ContributeResultDto> ContributeAsync(Player player, ContributeRequest req)
    {
        var amount = req.Amount ?? 0;
        if (amount <= 0)
            throw ApiException.BadRequest("Số vàng góp phải lớn hơn 0.");

        await using var tx = await db.Database.BeginTransactionAsync();

        var actor = await db.Players.FirstAsync(p => p.PlayerId == player.PlayerId);
        var member = await db.GuildMembers.FirstOrDefaultAsync(m => m.PlayerId == actor.PlayerId)
            ?? throw ApiException.Forbidden("Bạn không thuộc bang nào.");
        var guild = await db.Guilds.FirstAsync(g => g.GuildId == member.GuildId);

        if (amount > actor.Gold)
            throw ApiException.Conflict("Số vàng góp vượt quá Gold hiện có.");

        actor.Gold -= amount;
        guild.Treasury += amount;
        member.ContributedGold += amount;
        await db.SaveChangesAsync();
        await tx.CommitAsync();

        return new ContributeResultDto(actor.Gold, guild.Treasury, member.ContributedGold);
    }

    public async Task LeaveAsync(Player player)
    {
        var guildId = await RequireMembershipAsync(player);
        var member = await db.GuildMembers.FirstAsync(m => m.PlayerId == player.PlayerId);

        if (member.Rank == Ranks.Leader && await db.GuildMembers.CountAsync(m => m.GuildId == guildId) > 1)
            throw ApiException.Conflict("Leader không thể rời bang khi còn thành viên khác.");

        db.GuildMembers.Remove(member);
        await db.SaveChangesAsync();

        // Leader alone: leaving also removes the empty guild.
        if (member.Rank == Ranks.Leader && !await db.GuildMembers.AnyAsync(m => m.GuildId == guildId))
        {
            var guild = await db.Guilds.FirstOrDefaultAsync(g => g.GuildId == guildId);
            if (guild is not null)
            {
                db.Guilds.Remove(guild);
                await db.SaveChangesAsync();
            }
        }
    }

    public async Task<List<GuildJoinRequestDto>> GuildJoinRequestsAsync(Player player)
    {
        var guildId = await RequireMembershipAsync(player);
        return await db.JoinRequests.AsNoTracking()
            .Where(r => r.GuildId == guildId && r.Status == RequestStatus.Pending)
            .OrderBy(r => r.CreatedAt)
            .Select(r => new GuildJoinRequestDto(
                r.RequestId, r.PlayerId, r.Player.Username, r.Player.DisplayName, r.CreatedAt))
            .ToListAsync();
    }

    public async Task ApproveAsync(Player player, int requestId)
    {
        await using var tx = await db.Database.BeginTransactionAsync();

        var guildId = await RequireMembershipAsync(player);
        var request = await db.JoinRequests
            .FirstOrDefaultAsync(r => r.RequestId == requestId && r.GuildId == guildId)
            ?? throw ApiException.NotFound("Không tìm thấy đơn xin gia nhập.");

        if (request.Status != RequestStatus.Pending)
            throw ApiException.Conflict("Đơn không ở trạng thái chờ duyệt.");

        var guild = await db.Guilds.FirstAsync(g => g.GuildId == guildId);
        if (await db.GuildMembers.CountAsync(m => m.GuildId == guildId) >= guild.MaxMembers)
            throw ApiException.Conflict("Bang đã đủ người.");
        if (await db.GuildMembers.AnyAsync(m => m.PlayerId == request.PlayerId))
            throw ApiException.Conflict("Người gửi đơn đã có bang.");

        request.Status = RequestStatus.Accepted;
        request.HandledAt = DateTime.UtcNow;
        db.GuildMembers.Add(new GuildMember
        {
            PlayerId = request.PlayerId,
            GuildId = guildId,
            Rank = Ranks.Member,
            ContributedGold = 0,
            JoinedAt = DateTime.UtcNow
        });
        await db.SaveChangesAsync();
        await tx.CommitAsync();
    }

    public async Task RejectAsync(Player player, int requestId)
    {
        var guildId = await RequireMembershipAsync(player);
        var request = await db.JoinRequests
            .FirstOrDefaultAsync(r => r.RequestId == requestId && r.GuildId == guildId)
            ?? throw ApiException.NotFound("Không tìm thấy đơn xin gia nhập.");

        if (request.Status != RequestStatus.Pending)
            throw ApiException.Conflict("Đơn không ở trạng thái chờ duyệt.");

        request.Status = RequestStatus.Rejected;
        request.HandledAt = DateTime.UtcNow;
        await db.SaveChangesAsync();
    }

    public async Task KickAsync(Player player, int targetPlayerId)
    {
        var guildId = await RequireMembershipAsync(player);
        var actor = await db.GuildMembers.AsNoTracking().FirstAsync(m => m.PlayerId == player.PlayerId);
        var target = await db.GuildMembers
            .FirstOrDefaultAsync(m => m.PlayerId == targetPlayerId && m.GuildId == guildId)
            ?? throw ApiException.NotFound("Không tìm thấy thành viên trong bang.");

        if (RankOrder(target.Rank) <= RankOrder(actor.Rank))
            throw ApiException.Forbidden("Bạn chỉ có thể đuổi thành viên có chức vụ thấp hơn.");

        db.GuildMembers.Remove(target);
        await db.SaveChangesAsync();
    }

    public async Task UpdateAsync(Player player, UpdateGuildRequest req)
    {
        var guildId = await RequireMembershipAsync(player);
        var guild = await db.Guilds.FirstAsync(g => g.GuildId == guildId);
        var memberCount = await db.GuildMembers.CountAsync(m => m.GuildId == guildId);

        var name = (req.GuildName ?? "").Trim();
        if (name.Length == 0)
            throw ApiException.BadRequest("Tên bang không được để trống.");
        if (name.Length > 50)
            throw ApiException.BadRequest("Tên bang tối đa 50 ký tự.");

        var maxMembers = req.MaxMembers ?? guild.MaxMembers;
        if (maxMembers < MinMaxMembers || maxMembers > MaxMaxMembers)
            throw ApiException.BadRequest($"MaxMembers phải từ {MinMaxMembers} đến {MaxMaxMembers}.");
        if (maxMembers < memberCount)
            throw ApiException.Conflict("MaxMembers không được nhỏ hơn số thành viên hiện tại.");

        if (await db.Guilds.AnyAsync(g => g.GuildId != guildId && g.GuildName == name))
            throw ApiException.Conflict("Tên bang đã tồn tại.");

        guild.GuildName = name;
        guild.MaxMembers = maxMembers;
        await db.SaveChangesAsync();
    }

    public async Task PromoteAsync(Player player, int targetPlayerId)
    {
        var guildId = await RequireMembershipAsync(player);
        var target = await db.GuildMembers
            .FirstOrDefaultAsync(m => m.PlayerId == targetPlayerId && m.GuildId == guildId)
            ?? throw ApiException.NotFound("Không tìm thấy thành viên trong bang.");

        if (target.Rank != Ranks.Member)
            throw ApiException.Conflict("Chỉ có thể thăng chức thành viên có chức vụ Member.");

        if (await db.GuildMembers.CountAsync(m => m.GuildId == guildId && m.Rank == Ranks.Officer) >= MaxOfficers)
            throw ApiException.Conflict($"Mỗi bang tối đa {MaxOfficers} Officer.");

        target.Rank = Ranks.Officer;
        await db.SaveChangesAsync();
    }

    public async Task DemoteAsync(Player player, int targetPlayerId)
    {
        var guildId = await RequireMembershipAsync(player);
        var target = await db.GuildMembers
            .FirstOrDefaultAsync(m => m.PlayerId == targetPlayerId && m.GuildId == guildId)
            ?? throw ApiException.NotFound("Không tìm thấy thành viên trong bang.");

        if (target.Rank != Ranks.Officer)
            throw ApiException.Conflict("Chỉ có thể giáng chức thành viên có chức vụ Officer.");

        target.Rank = Ranks.Member;
        await db.SaveChangesAsync();
    }

    public async Task TransferLeaderAsync(Player player, TransferLeaderRequest req)
    {
        var targetPlayerId = req.PlayerId ?? 0;
        await using var tx = await db.Database.BeginTransactionAsync();

        var guildId = await RequireMembershipAsync(player);
        var current = await db.GuildMembers.FirstAsync(m => m.PlayerId == player.PlayerId);
        var target = await db.GuildMembers
            .FirstOrDefaultAsync(m => m.PlayerId == targetPlayerId && m.GuildId == guildId)
            ?? throw ApiException.NotFound("Không tìm thấy thành viên trong bang.");

        if (target.PlayerId == current.PlayerId)
            throw ApiException.Conflict("Không thể nhường chức Leader cho chính mình.");

        target.Rank = Ranks.Leader;
        current.Rank = Ranks.Member;
        await db.SaveChangesAsync();
        await tx.CommitAsync();
    }

    public async Task DisbandAsync(Player player)
    {
        await using var tx = await db.Database.BeginTransactionAsync();

        var guildId = await RequireMembershipAsync(player);
        var member = await db.GuildMembers.FirstAsync(m => m.PlayerId == player.PlayerId);

        if (await db.GuildMembers.CountAsync(m => m.GuildId == guildId) > 1)
            throw ApiException.Conflict("Chỉ có thể giải tán bang khi bạn là thành viên duy nhất.");

        var guild = await db.Guilds.FirstAsync(g => g.GuildId == guildId);
        var leader = await db.Players.FirstAsync(p => p.PlayerId == member.PlayerId);

        leader.Gold += guild.Treasury;
        guild.Treasury = 0;

        var now = DateTime.UtcNow;
        var pending = await db.JoinRequests
            .Where(r => r.GuildId == guildId && r.Status == RequestStatus.Pending)
            .ToListAsync();
        foreach (var r in pending)
        {
            r.Status = RequestStatus.Rejected;
            r.HandledAt = now;
        }

        await db.SaveChangesAsync();

        db.GuildMembers.Remove(member);
        db.Guilds.Remove(guild);
        await db.SaveChangesAsync();
        await tx.CommitAsync();
    }

    private async Task<int> RequireMembershipAsync(Player player)
    {
        var guildId = await db.GuildMembers.AsNoTracking()
            .Where(m => m.PlayerId == player.PlayerId)
            .Select(m => (int?)m.GuildId)
            .FirstOrDefaultAsync();

        return guildId ?? throw ApiException.Forbidden("Bạn không thuộc bang nào.");
    }

    private static int RankOrder(string rank) => rank switch
    {
        Ranks.Leader => 0,
        Ranks.Officer => 1,
        _ => 2
    };
}
