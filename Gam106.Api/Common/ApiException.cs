namespace Gam106.Api.Common;

/// <summary>Business failure carrying an HTTP status and a Vietnamese message.</summary>
public class ApiException(int statusCode, string message) : Exception(message)
{
    public int StatusCode { get; } = statusCode;

    public static ApiException BadRequest(string m) => new(400, m);
    public static ApiException Unauthorized(string m) => new(401, m);
    public static ApiException Forbidden(string m) => new(403, m);
    public static ApiException NotFound(string m) => new(404, m);
    public static ApiException Conflict(string m) => new(409, m);
}
