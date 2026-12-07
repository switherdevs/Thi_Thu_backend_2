namespace Gam106.Api.Contracts;

public record CreateGuildRequest(string? GuildName);
public record UpdateGuildRequest(string? GuildName, int? MaxMembers);
public record ContributeRequest(int? Amount);
public record TransferLeaderRequest(int? PlayerId);

public record GuildListItemDto(
    string GuildName,
    string? LeaderName,
    int CurrentMembers,
    int MaxMembers,
    int Treasury);

public record GuildDetailDto(
    int GuildId,
    string GuildName,
    int MaxMembers,
    int Treasury,
    DateTime CreatedAt);

public record GuildMemberDto(
    int PlayerId,
    string Username,
    string DisplayName,
    string Rank,
    int ContributedGold,
    DateTime JoinedAt);

public record JoinRequestDto(
    int RequestId,
    int? GuildId,
    string? GuildName,
    string Status,
    DateTime CreatedAt,
    DateTime? HandledAt);

public record GuildJoinRequestDto(
    int RequestId,
    int PlayerId,
    string Username,
    string DisplayName,
    DateTime CreatedAt);

public record ContributeResultDto(int Gold, int Treasury, int ContributedGold);
