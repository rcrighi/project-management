namespace Kronyx.Application.Auth;

public record LoginRequest(string Login, string Password);

public record LoginResponse(string Token, DateTime ExpiresAt, string Name, string Login);
