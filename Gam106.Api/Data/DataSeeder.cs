using Gam106.Api.Data;
using Gam106.Api.Data.Entities;
using Gam106.Api.Services;
using Microsoft.EntityFrameworkCore;

namespace Gam106.Api.Data;

/// <summary>Idempotent seed: re-running never duplicates rows.</summary>
public static class DataSeeder
{
    private const string DefaultPassword = "Abc@123";

    public static async Task SeedAsync(AppDbContext db)
    {
        if (await db.Players.AnyAsync()) return;

        var now = DateTime.UtcNow;
        var hash = PasswordHasher.Hash(DefaultPassword);

        Player NewPlayer(string username, string displayName, string role = Roles.Player) => new()
        {
            Username = username,
            DisplayName = displayName,
            PasswordHash = hash,
            Gold = 1000,
            Role = role,
            IsLocked = false
        };

        var admin = NewPlayer("admin", "Quản trị viên", Roles.Admin);
        var p1 = NewPlayer("player01", "Nguyễn Văn An");
        var p2 = NewPlayer("player02", "Trần Thị Bình");
        var p3 = NewPlayer("player03", "Lê Văn Cường");
        var p4 = NewPlayer("player04", "Phạm Thị Dung");
        var p5 = NewPlayer("player05", "Hoàng Văn Em");
        var p6 = NewPlayer("player06", "Vũ Thị Phượng");
        var p7 = NewPlayer("player07", "Đặng Văn Giang");
        var p8 = NewPlayer("player08", "Bùi Thị Hoa");
        var p9 = NewPlayer("player09", "Ngô Văn Inh");
        var p10 = NewPlayer("player10", "Dương Thị Kim");
        var p11 = NewPlayer("player11", "Lý Văn Long");

        db.Players.AddRange(admin, p1, p2, p3, p4, p5, p6, p7, p8, p9, p10, p11);
        await db.SaveChangesAsync();

        var guildA = new Guild { GuildName = "Rồng Lửa", MaxMembers = 10, Treasury = 1200, CreatedAt = now };
        var guildB = new Guild { GuildName = "Bão Tố", MaxMembers = 10, Treasury = 800, CreatedAt = now };
        db.Guilds.AddRange(guildA, guildB);
        await db.SaveChangesAsync();

        GuildMember Member(Player p, Guild g, string rank, int contributed) => new()
        {
            PlayerId = p.PlayerId,
            GuildId = g.GuildId,
            Rank = rank,
            ContributedGold = contributed,
            JoinedAt = now
        };

        db.GuildMembers.AddRange(
            Member(p1, guildA, Ranks.Leader, 500),
            Member(p2, guildA, Ranks.Officer, 300),
            Member(p3, guildA, Ranks.Member, 100),
            Member(p4, guildA, Ranks.Member, 50),
            Member(p5, guildB, Ranks.Leader, 400),
            Member(p6, guildB, Ranks.Officer, 200),
            Member(p7, guildB, Ranks.Member, 100),
            // p9 accepted into guildB so the Accepted request below stays consistent.
            Member(p9, guildB, Ranks.Member, 0));
        await db.SaveChangesAsync();

        // p8, p10, p11 stay guild-less. Requests cover all three statuses.
        db.JoinRequests.AddRange(
            new JoinRequest
            {
                PlayerId = p8.PlayerId,
                GuildId = guildA.GuildId,
                Status = RequestStatus.Pending,
                CreatedAt = now
            },
            new JoinRequest
            {
                PlayerId = p9.PlayerId, GuildId = guildB.GuildId, Status = RequestStatus.Accepted,
                CreatedAt = now.AddDays(-3), HandledAt = now.AddDays(-2)
            },
            new JoinRequest
            {
                PlayerId = p10.PlayerId, GuildId = guildA.GuildId, Status = RequestStatus.Rejected,
                CreatedAt = now.AddDays(-4), HandledAt = now.AddDays(-3)
            });
        await db.SaveChangesAsync();
    }
}
