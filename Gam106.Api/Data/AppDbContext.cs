using Gam106.Api.Data.Entities;
using Microsoft.EntityFrameworkCore;

namespace Gam106.Api.Data;

public class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<Player> Players => Set<Player>();
    public DbSet<Guild> Guilds => Set<Guild>();
    public DbSet<GuildMember> GuildMembers => Set<GuildMember>();
    public DbSet<JoinRequest> JoinRequests => Set<JoinRequest>();
    public DbSet<Session> Sessions => Set<Session>();

    protected override void OnModelCreating(ModelBuilder b)
    {
        b.Entity<Player>(e =>
        {
            e.ToTable("Player", t => t.HasCheckConstraint("CK_Player_Gold", "`Gold` >= 0"));
            e.HasKey(x => x.PlayerId);
            e.Property(x => x.Username).HasColumnType("varchar(20)").UseCollation("utf8mb4_unicode_ci").IsRequired();
            e.HasIndex(x => x.Username).IsUnique();
            e.Property(x => x.DisplayName).HasColumnType("varchar(50)").UseCollation("utf8mb4_unicode_ci").IsRequired();
            e.Property(x => x.PasswordHash).HasColumnType("varchar(255)").IsRequired();
            e.Property(x => x.Gold).HasDefaultValue(1000);
            e.Property(x => x.Role).HasColumnType("varchar(10)").IsRequired();
            e.Property(x => x.IsLocked).HasColumnType("bit(1)").HasDefaultValue(false);
        });

        b.Entity<Guild>(e =>
        {
            e.ToTable("Guild", t => t.HasCheckConstraint("CK_Guild_Treasury", "`Treasury` >= 0"));
            e.HasKey(x => x.GuildId);
            e.Property(x => x.GuildName).HasColumnType("varchar(50)").UseCollation("utf8mb4_unicode_ci").IsRequired();
            e.HasIndex(x => x.GuildName).IsUnique();
            e.Property(x => x.MaxMembers).IsRequired();
            e.Property(x => x.Treasury).IsRequired();
            e.Property(x => x.CreatedAt).HasColumnType("datetime").IsRequired();
        });

        b.Entity<GuildMember>(e =>
        {
            e.ToTable("GuildMember",
                t => t.HasCheckConstraint("CK_GuildMember_ContributedGold", "`ContributedGold` >= 0"));
            e.HasKey(x => x.PlayerId);
            e.HasOne(x => x.Player).WithOne(p => p.Membership)
                .HasForeignKey<GuildMember>(x => x.PlayerId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.Guild).WithMany(g => g.Members)
                .HasForeignKey(x => x.GuildId).OnDelete(DeleteBehavior.Cascade);
            e.Property(x => x.Rank).HasColumnType("varchar(10)").IsRequired();
            e.Property(x => x.ContributedGold).IsRequired();
            e.Property(x => x.JoinedAt).HasColumnType("datetime").IsRequired();
        });

        b.Entity<JoinRequest>(e =>
        {
            e.ToTable("JoinRequest");
            e.HasKey(x => x.RequestId);
            e.HasOne(x => x.Player).WithMany(p => p.JoinRequests)
                .HasForeignKey(x => x.PlayerId).OnDelete(DeleteBehavior.Cascade);
            // GuildId nullable + SET NULL: disband marks Pending -> Rejected, history must survive guild deletion.
            e.HasOne(x => x.Guild).WithMany(g => g.JoinRequests)
                .HasForeignKey(x => x.GuildId).OnDelete(DeleteBehavior.SetNull);
            e.Property(x => x.Status).HasColumnType("varchar(10)").IsRequired();
            e.Property(x => x.CreatedAt).HasColumnType("datetime").IsRequired();
            e.Property(x => x.HandledAt).HasColumnType("datetime");
        });

        b.Entity<Session>(e =>
        {
            e.ToTable("Session");
            e.HasKey(x => x.SessionId);
            e.HasOne(x => x.Player).WithMany(p => p.Sessions)
                .HasForeignKey(x => x.PlayerId).OnDelete(DeleteBehavior.Cascade);
            e.Property(x => x.CreatedAt).HasColumnType("datetime").IsRequired();
            e.Property(x => x.ExpiresAt).HasColumnType("datetime").IsRequired();
            e.Property(x => x.RevokedAt).HasColumnType("datetime");
        });
    }
}
