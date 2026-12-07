using System.Text.Json;
using Gam106.Api.Common;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Authorization.Policy;

namespace Gam106.Api.Auth;

/// <summary>Authorization failures return {"message": "..."} instead of an empty body.</summary>
public class JsonAuthorizationResultHandler : IAuthorizationMiddlewareResultHandler
{
    private readonly AuthorizationMiddlewareResultHandler _default = new();

    public async Task HandleAsync(
        RequestDelegate next,
        HttpContext context,
        AuthorizationPolicy policy,
        PolicyAuthorizationResult authorizeResult)
    {
        if (authorizeResult.Forbidden || authorizeResult.Challenged)
        {
            var (status, message) = authorizeResult.Forbidden
                ? (403, "Bạn không có quyền thực hiện chức năng này.")
                : (401, "Bạn cần đăng nhập để thực hiện chức năng này.");

            context.Response.StatusCode = status;
            context.Response.ContentType = "application/json; charset=utf-8";
            await context.Response.WriteAsync(JsonSerializer.Serialize(new { message }, JsonDefaults.Response));
            return;
        }

        await _default.HandleAsync(next, context, policy, authorizeResult);
    }
}
