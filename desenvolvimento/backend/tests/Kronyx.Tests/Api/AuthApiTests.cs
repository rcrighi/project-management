using System.Net;
using System.Net.Http.Json;
using Kronyx.Application.Auth;

namespace Kronyx.Tests.Api;

public class AuthApiTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private readonly HttpClient _client = factory.CreateClient();

    [Fact]
    public async Task Login_ValidCredentials_ReturnsToken()
    {
        var response = await _client.PostAsJsonAsync("/api/auth/login", new LoginRequest("Admin", "admin123"));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<LoginResponse>();
        Assert.False(string.IsNullOrEmpty(body!.Token));
        Assert.Equal("admin", body.Login);
        Assert.True(body.ExpiresAt > DateTime.UtcNow);
    }

    [Theory]
    [InlineData("admin", "errada")]
    [InlineData("inexistente", "admin123")]
    [InlineData("", "")]
    public async Task Login_InvalidCredentials_ReturnsUnauthorized(string login, string password)
    {
        var response = await _client.PostAsJsonAsync("/api/auth/login", new LoginRequest(login, password));

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Token_AllowsAccessToProtectedEndpoint()
    {
        var authed = factory.CreateAuthenticatedClient();

        var response = await authed.GetAsync("/api/customers");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }
}
