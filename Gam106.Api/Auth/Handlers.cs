using Gam106.Api.Data;
using Gam106.Api.Data.Entities;
using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;

namespace Gam106.Api.Auth;

/// <summary>Admin check uses the DB role loaded this request, never a token claim.</summary>
public class AdminHandler(CurrentUser currentUser) : AuthorizationHandler<AdminRequirement>
{
    protected override Task HandleRequirementAsync(AuthorizationHandlerContext context, AdminRequirement requirement)
    {
        if (currentUser.Player?.Role == Roles.Admin) context.Succeed(requirement);
        return Task.CompletedTask;
    }
}

/// <summary>
/// Guild rank is read from GuildMember at call time, so demotion/kick/transfer take effect immediately.
/// </summary>
public class GuildRankHandler(CurrentUser currentUser, AppDbContext db)
    : AuthorizationHandler<GuildRankRequirement>
{
    protected override async Task HandleRequirementAsync(
        AuthorizationHandlerContext context,
        GuildRankRequirement requirement)
    {
        if (currentUser.Player is null) return;

        var rank = await db.GuildMembers.AsNoTracking()
            .Where(m => m.PlayerId == currentUser.Player.PlayerId)
            .Select(m => m.Rank)
            .FirstOrDefaultAsync();

        if (rank is not null && requirement.AllowedRanks.Contains(rank)) context.Succeed(requirement);
    }
}
