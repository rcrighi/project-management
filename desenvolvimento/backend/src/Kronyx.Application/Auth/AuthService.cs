using Kronyx.Application.Common;
using Kronyx.Domain.Settings;
using Kronyx.Domain.Users;

namespace Kronyx.Application.Auth;

public class AuthService(IUserRepository users, IPasswordHasher hasher, ITokenService tokens, ISettingsRepository settingsRepository) : IAuthService
{
    private const string InvalidCredentials = "Login ou senha inválidos.";

    public async Task<LoginResponse> LoginAsync(LoginRequest request, CancellationToken ct = default)
    {
        var settings = await settingsRepository.GetAsync(ct);
        if (settings.LoginType == LoginType.Sso)
            throw new UnauthorizedException("O login por usuário e senha está desabilitado. Use o SSO.");

        if (string.IsNullOrWhiteSpace(request.Login) || string.IsNullOrEmpty(request.Password))
            throw new UnauthorizedException(InvalidCredentials);

        var now = DateTime.UtcNow;
        var user = await users.GetByLoginAsync(request.Login.Trim().ToLowerInvariant(), ct);
        if (user is null || !user.Active)
            throw new UnauthorizedException(InvalidCredentials);

        if (user.IsLocked(now))
        {
            var minutes = Math.Max(1, (int)Math.Ceiling((user.LockedUntil!.Value - now).TotalMinutes));
            throw new UnauthorizedException($"Usuário bloqueado por excesso de tentativas. Tente novamente em {minutes} minuto(s).");
        }

        if (!hasher.Verify(user.PasswordHash, request.Password))
        {
            user.RegisterFailure(settings.MaxLoginAttempts, settings.LockoutMinutes, now);
            await users.SaveChangesAsync(ct);
            throw new UnauthorizedException(InvalidCredentials);
        }

        user.RegisterSuccess();
        await users.SaveChangesAsync(ct);

        var token = tokens.Generate(user, TimeSpan.FromMinutes(settings.SessionExpirationMinutes));
        return new LoginResponse(token.Value, token.ExpiresAt, user.Name, user.Login);
    }
}
