using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Kronyx.Application.Auth;
using Kronyx.Application.Settings;
using Kronyx.Domain.Settings;

namespace Kronyx.Tests.Api;

public class SettingsApiTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private static readonly JsonSerializerOptions J = new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } };

    private static SsoProviderData Ad(string name, string? password = "segredo")
        => new(name, SsoProviderType.ActiveDirectory, true,
            new ActiveDirectoryData("ldap://ad", 389, false, "DC=x", "x.local", "svc", password, null), null, null);

    [Fact]
    public async Task Public_IsAnonymous_AndHidesSecrets()
    {
        var client = factory.CreateAuthenticatedClient();
        await client.PostAsJsonAsync("/api/settings/login/sso-providers", Ad("AD Publico"), J);

        var pub = await factory.CreateClient().GetFromJsonAsync<PublicSettingsResponse>("/api/settings/public", J);

        Assert.Contains(pub!.SsoProviders, p => p.Name == "AD Publico");
        var raw = await factory.CreateClient().GetStringAsync("/api/settings/public");
        Assert.DoesNotContain("segredo", raw);
    }

    [Fact]
    public async Task Admin_Endpoints_RequireToken()
    {
        var anon = factory.CreateClient();
        Assert.Equal(HttpStatusCode.Unauthorized, (await anon.GetAsync("/api/settings")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anon.PutAsJsonAsync("/api/settings/general", new GeneralSettingsRequest("X", null), J)).StatusCode);
    }

    [Fact]
    public async Task General_Update_PersistsAndValidates()
    {
        var client = factory.CreateAuthenticatedClient();

        var ok = await client.PutAsJsonAsync("/api/settings/general", new GeneralSettingsRequest("Acme PM", "ajuda@acme.com"), J);
        Assert.Equal(HttpStatusCode.OK, ok.StatusCode);
        var settings = await client.GetFromJsonAsync<SettingsResponse>("/api/settings", J);
        Assert.Equal("Acme PM", settings!.General.AppName);

        var bad = await client.PutAsJsonAsync("/api/settings/general", new GeneralSettingsRequest("", null), J);
        Assert.Equal(HttpStatusCode.BadRequest, bad.StatusCode);
    }

    [Fact]
    public async Task Security_Update_PersistsAndValidates()
    {
        var client = factory.CreateAuthenticatedClient();

        var ok = await client.PutAsJsonAsync("/api/settings/login/security", new SecuritySettingsRequest(true, 60, 4, 20, 60), J);
        Assert.Equal(HttpStatusCode.OK, ok.StatusCode);
        var s = (await client.GetFromJsonAsync<SettingsResponse>("/api/settings", J))!.Login.Security;
        Assert.Equal((true, 60, 4, 20, 60), (s.RequirePeriodicPasswordChange, s.PasswordValidityDays, s.MaxLoginAttempts, s.LockoutMinutes, s.SessionExpirationMinutes));

        var bad = await client.PutAsJsonAsync("/api/settings/login/security", new SecuritySettingsRequest(false, 0, 4, 20, 60), J);
        Assert.Equal(HttpStatusCode.BadRequest, bad.StatusCode);

        await client.PutAsJsonAsync("/api/settings/login/security", new SecuritySettingsRequest(false, 90, 5, 15, 30), J);
    }

    [Fact]
    public async Task SsoProvider_Crud_NeverReturnsSecrets_AndRejectsDuplicates()
    {
        var client = factory.CreateAuthenticatedClient();

        var create = await client.PostAsJsonAsync("/api/settings/login/sso-providers", Ad("AD Crud"), J);
        Assert.Equal(HttpStatusCode.Created, create.StatusCode);
        Assert.DoesNotContain("segredo", await create.Content.ReadAsStringAsync());
        var created = await create.Content.ReadFromJsonAsync<SsoProviderResponse>(J);

        var dup = await client.PostAsJsonAsync("/api/settings/login/sso-providers", Ad("ad crud"), J);
        Assert.Equal(HttpStatusCode.Conflict, dup.StatusCode);

        var update = await client.PutAsJsonAsync($"/api/settings/login/sso-providers/{created!.Id}", Ad("AD Crud 2", ""), J);
        Assert.Equal(HttpStatusCode.OK, update.StatusCode);

        var bad = await client.PostAsJsonAsync("/api/settings/login/sso-providers", Ad("Sem senha", null), J);
        Assert.Equal(HttpStatusCode.BadRequest, bad.StatusCode);

        Assert.Equal(HttpStatusCode.NoContent, (await client.DeleteAsync($"/api/settings/login/sso-providers/{created.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.DeleteAsync($"/api/settings/login/sso-providers/{created.Id}")).StatusCode);
    }

    [Fact]
    public async Task LoginType_Sso_DisablesPasswordLogin()
    {
        using var isolated = new ApiFactory();
        var client = isolated.CreateAuthenticatedClient();
        var withoutProvider = await client.PutAsJsonAsync("/api/settings/login", new LoginSettingsRequest(LoginType.Sso, null), J);
        Assert.Equal(HttpStatusCode.BadRequest, withoutProvider.StatusCode);

        await client.PostAsJsonAsync("/api/settings/login/sso-providers", Ad("AD Login Type"), J);
        await client.PutAsJsonAsync("/api/settings/login", new LoginSettingsRequest(LoginType.Sso, null), J);

        var blocked = await isolated.CreateClient().PostAsJsonAsync("/api/auth/login", new LoginRequest("admin", "admin123"), J);
        Assert.Equal(HttpStatusCode.Unauthorized, blocked.StatusCode);

        await client.PutAsJsonAsync("/api/settings/login", new LoginSettingsRequest(LoginType.Single, null), J);
        var allowed = await isolated.CreateClient().PostAsJsonAsync("/api/auth/login", new LoginRequest("admin", "admin123"), J);
        Assert.Equal(HttpStatusCode.OK, allowed.StatusCode);
    }

    [Fact]
    public async Task Login_LocksAfterTooManyFailures()
    {
        using var isolated = new ApiFactory();
        var client = isolated.CreateAuthenticatedClient();
        await client.PutAsJsonAsync("/api/settings/login/security", new SecuritySettingsRequest(false, 90, 2, 10, 30), J);

        var anon = isolated.CreateClient();
        await anon.PostAsJsonAsync("/api/auth/login", new LoginRequest("admin", "x"), J);
        await anon.PostAsJsonAsync("/api/auth/login", new LoginRequest("admin", "x"), J);
        var locked = await anon.PostAsJsonAsync("/api/auth/login", new LoginRequest("admin", "admin123"), J);

        Assert.Equal(HttpStatusCode.Unauthorized, locked.StatusCode);
        Assert.Contains("bloqueado", await locked.Content.ReadAsStringAsync());
    }
}
