namespace Kronyx.Domain.Users;

public interface IUserRepository
{
    Task<User?> GetByLoginAsync(string login, CancellationToken ct = default);
    /// <summary>Usuários ativos, em ordem alfabética (base das menções).</summary>
    Task<IReadOnlyList<User>> ListActiveAsync(CancellationToken ct = default);
    Task<bool> AnyAsync(CancellationToken ct = default);
    Task AddAsync(User user, CancellationToken ct = default);
    Task SaveChangesAsync(CancellationToken ct = default);
}
