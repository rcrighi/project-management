using Kronyx.Domain.Users;
using Microsoft.EntityFrameworkCore;

namespace Kronyx.Infrastructure.Persistence;

public static class DbSeeder
{
    /// <summary>Cria o usuário administrador inicial quando ainda não existe nenhum usuário.</summary>
    public static async Task SeedAdminAsync(AppDbContext db, IPasswordHasher hasher, string login, string password, CancellationToken ct = default)
    {
        if (await db.Users.AnyAsync(ct)) return;
        db.Users.Add(User.Create("Administrador", login, hasher.Hash(password)));
        await db.SaveChangesAsync(ct);
    }
}
