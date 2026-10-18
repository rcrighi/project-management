using Kronyx.Domain.Users;

namespace Kronyx.Application.Auth;

public record AccessToken(string Value, DateTime ExpiresAt);

public interface ITokenService
{
    AccessToken Generate(User user, TimeSpan lifetime);
}
