namespace Gam106.Api.Contracts;

public record RegisterRequest(string? Username, string? Password, string? DisplayName);
public record LoginRequest(string? Username, string? Password);
public record ChangePasswordRequest(string? CurrentPassword, string? NewPassword);
