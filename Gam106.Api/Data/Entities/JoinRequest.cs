namespace Gam106.Api.Data.Entities;

public class JoinRequest
{
    public int RequestId { get; set; }
    public int PlayerId { get; set; }
    // Nullable so a disbanded guild can keep its request history (FK ON DELETE SET NULL).
    public int? GuildId { get; set; }
    public string Status { get; set; } = RequestStatus.Pending;
    public DateTime CreatedAt { get; set; }
    public DateTime? HandledAt { get; set; }

    public Player Player { get; set; } = null!;
    public Guild? Guild { get; set; }
}
