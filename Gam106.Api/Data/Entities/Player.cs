namespace Gam106.Api.Data.Entities;

public class Player
{
    public int PlayerId { get; set; }
    public string Username { get; set; } = null!;
    public string DisplayName { get; set; } = null!;
    public string PasswordHash { get; set; } = null!;
    public int Gold { get; set; } = 1000;
    public string Role { get; set; } = Roles.Player;
    public bool IsLocked { get; set; }

    public GuildMember? Membership { get; set; }
    public ICollection<JoinRequest> JoinRequests { get; set; } = new List<JoinRequest>();
    public ICollection<Session> Sessions { get; set; } = new List<Session>();
}
