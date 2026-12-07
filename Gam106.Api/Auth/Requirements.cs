using Gam106.Api.Data.Entities;

namespace Gam106.Api.Auth;

/// <summary>Authenticated player, reloaded from DB on every request by PlayerContextMiddleware.</summary>
public class CurrentUser
{
    public Player? Player { get; set; }
    public int SessionId { get; set; }
}

public static class Policies
{
    public const string Admin = "Admin";
    public const string GuildMember = "GuildMember";
    public const string GuildOfficer = "GuildOfficer";
    public const string GuildLeader = "GuildLeader";
}

public class AdminRequirement : Microsoft.AspNetCore.Authorization.IAuthorizationRequirement;

public class GuildRankRequirement(string[] allowedRanks) : Microsoft.AspNetCore.Authorization.IAuthorizationRequirement
{
    public IReadOnlyCollection<string> AllowedRanks { get; } = allowedRanks;
}
