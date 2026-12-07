namespace Gam106.Api.Contracts;

public record ProfileDto(
    string Username,
    string DisplayName,
    int Gold,
    string Role,
    string? GuildName,
    string? Rank,
    int? ContributedGold);

public record AdminPlayerDto(
    int PlayerId,
    string Username,
    string DisplayName,
    int Gold,
    string Role,
    bool IsLocked,
    string? GuildName);
