namespace Gam106.Api.Data.Entities;

public class Session
{
    public int SessionId { get; set; }
    public int PlayerId { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime ExpiresAt { get; set; }
    public DateTime? RevokedAt { get; set; }

    public Player Player { get; set; } = null!;
}
