using System.Net.Http.Json;
using Kronyx.Application.Auth;
using Kronyx.Infrastructure.Persistence;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Kronyx.Tests.Api;

public class ApiFactory : WebApplicationFactory<Program>
{
    /// <summary>Cliente HTTP já autenticado com o usuário administrador semeado.</summary>
    public HttpClient CreateAuthenticatedClient()
    {
        var client = CreateClient();
        var response = client.PostAsJsonAsync("/api/auth/login", new LoginRequest("admin", "admin123")).GetAwaiter().GetResult();
        response.EnsureSuccessStatusCode();
        var login = response.Content.ReadFromJsonAsync<LoginResponse>().GetAwaiter().GetResult();
        client.DefaultRequestHeaders.Authorization = new("Bearer", login!.Token);
        return client;
    }

    private readonly string _dbName = Guid.NewGuid().ToString();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.UseSetting("Jwt:Key", "test-signing-key-0123456789-abcdefghijklmnop");
        builder.UseSetting("Auth:SeedAdmin", "true");
        builder.UseSetting("Auth:AdminLogin", "admin");
        builder.UseSetting("Auth:AdminPassword", "admin123");
        builder.ConfigureServices(services =>
        {
            var toRemove = services.Where(d =>
                d.ServiceType == typeof(DbContextOptions<AppDbContext>) ||
                d.ServiceType == typeof(DbContextOptions) ||
                d.ServiceType.IsGenericType &&
                d.ServiceType.GetGenericTypeDefinition().Name.StartsWith("IDbContextOptionsConfiguration"))
                .ToList();
            foreach (var d in toRemove) services.Remove(d);

            services.AddDbContext<AppDbContext>(o => o.UseInMemoryDatabase(_dbName));
        });
    }
}
