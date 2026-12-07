namespace Gam106.Api.Data.Entities;

public class GuildMember
{
    public int PlayerId { get; set; }
    public int GuildId { get; set; }
    public string Rank { get; set; } = Ranks.Member;
    public int ContributedGold { get; set; }
    public DateTime JoinedAt { get; set; }

    public Player Player { get; set; } = null!;
    public Guild Guild { get; set; } = null!;
}
