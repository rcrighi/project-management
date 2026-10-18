using Kronyx.Domain.Common;

namespace Kronyx.Domain.Users;

public class User : Entity
{
    public string Name { get; private set; } = string.Empty;
    public string Login { get; private set; } = string.Empty;
    public string PasswordHash { get; private set; } = string.Empty;
    public bool Active { get; private set; } = true;
    public int FailedAttempts { get; private set; }
    public DateTime? LockedUntil { get; private set; }
    public DateTime CreatedAt { get; private set; } = DateTime.UtcNow;

    private User() { }

    public static User Create(string name, string login, string passwordHash)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new DomainException("O nome é obrigatório.");
        if (string.IsNullOrWhiteSpace(login))
            throw new DomainException("O login é obrigatório.");
        if (string.IsNullOrWhiteSpace(passwordHash))
            throw new DomainException("A senha é obrigatória.");

        return new User { Name = name.Trim(), Login = login.Trim().ToLowerInvariant(), PasswordHash = passwordHash };
    }

    public void Deactivate() => Active = false;

    public bool IsLocked(DateTime now) => LockedUntil is not null && LockedUntil > now;

    public void RegisterFailure(int maxAttempts, int lockoutMinutes, DateTime now)
    {
        FailedAttempts++;
        if (FailedAttempts >= maxAttempts)
        {
            LockedUntil = now.AddMinutes(lockoutMinutes);
            FailedAttempts = 0;
        }
    }

    public void RegisterSuccess()
    {
        FailedAttempts = 0;
        LockedUntil = null;
    }
}
