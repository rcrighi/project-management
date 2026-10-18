using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Kronyx.Application.Notifications;
using Kronyx.Domain.Settings;
using Microsoft.Extensions.DependencyInjection;

namespace Kronyx.Tests.Api;

public class FakeEmailSender : IEmailSender
{
    public SmtpAccount? LastAccount { get; private set; }
    public EmailMessage? LastMessage { get; private set; }
    public string? Fail { get; set; }
    public Task SendAsync(SmtpAccount account, EmailMessage message, CancellationToken ct = default)
    {
        LastAccount = account;
        LastMessage = message;
        return Fail is null ? Task.CompletedTask : Task.FromException(new EmailSendException(Fail));
    }
}

public class NotificationSettingsApiTests : IClassFixture<ApiFactory>
{
    private static readonly JsonSerializerOptions J = new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } };
    private readonly FakeEmailSender _email = new();
    private readonly HttpClient _client;
    private readonly HttpClient _anonymous;

    public NotificationSettingsApiTests(ApiFactory factory)
    {
        var f = factory.WithWebHostBuilder(b => b.ConfigureServices(s =>
        {
            foreach (var d in s.Where(d => d.ServiceType == typeof(IEmailSender)).ToList()) s.Remove(d);
            s.AddSingleton<IEmailSender>(_email);
        }));
        _anonymous = f.CreateClient();
        _client = f.CreateClient();
        var login = _client.PostAsJsonAsync("/api/auth/login", new Kronyx.Application.Auth.LoginRequest("admin", "admin123")).GetAwaiter().GetResult();
        _client.DefaultRequestHeaders.Authorization = new("Bearer", login.Content.ReadFromJsonAsync<Kronyx.Application.Auth.LoginResponse>().GetAwaiter().GetResult()!.Token);
    }

    private static NotificationSettingsRequest Req(bool enabled = true, string? host = "smtp.exemplo.com", int port = 587, SmtpSecurity sec = SmtpSecurity.StartTls,
        string? user = "robo@exemplo.com", string? password = "segredo-123", bool clear = false, string? name = "Kronyx", string? from = "Robo@Exemplo.com")
        => new(enabled, host, port, sec, user, password, clear, name, from);

    private Task<HttpResponseMessage> Put(NotificationSettingsRequest r) => _client.PutAsJsonAsync("/api/settings/notifications", r, J);
    private async Task<NotificationSettingsResponse> GetAsync() => (await _client.GetFromJsonAsync<NotificationSettingsResponse>("/api/settings/notifications", J))!;

    [Fact]
    public async Task RequiresToken()
    {
        Assert.Equal(HttpStatusCode.Unauthorized, (await _anonymous.GetAsync("/api/settings/notifications")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await _anonymous.PutAsJsonAsync("/api/settings/notifications", Req(), J)).StatusCode);
    }

    [Fact]
    public async Task Save_PersistsTheAccount_AndNeverReturnsThePassword()
    {
        var put = await Put(Req());
        Assert.Equal(HttpStatusCode.OK, put.StatusCode);
        var raw = await put.Content.ReadAsStringAsync();
        Assert.DoesNotContain("segredo-123", raw);

        var s = await GetAsync();
        Assert.True(s.Enabled);
        Assert.Equal("smtp.exemplo.com", s.Host);
        Assert.Equal(587, s.Port);
        Assert.Equal(SmtpSecurity.StartTls, s.Security);
        Assert.Equal("robo@exemplo.com", s.Username);
        Assert.True(s.HasPassword);
        Assert.Equal("robo@exemplo.com", s.FromEmail); // normalizado em minúsculas
        Assert.DoesNotContain("segredo-123", await _client.GetStringAsync("/api/settings/notifications"));
    }

    [Fact]
    public async Task Save_WithoutPassword_KeepsTheStoredOne_AndClearRemovesIt()
    {
        await Put(Req(password: "segredo-123"));
        await Put(Req(password: "", host: "smtp2.exemplo.com"));
        var kept = await GetAsync();
        Assert.True(kept.HasPassword);
        Assert.Equal("smtp2.exemplo.com", kept.Host);

        await Put(Req(password: null, clear: true));
        Assert.False((await GetAsync()).HasPassword);
    }

    [Fact]
    public async Task Save_ValidatesTheAccount()
    {
        Assert.Equal(HttpStatusCode.BadRequest, (await Put(Req(host: " "))).StatusCode);                   // ativa sem servidor
        Assert.Equal(HttpStatusCode.BadRequest, (await Put(Req(from: ""))).StatusCode);                    // ativa sem remetente
        Assert.Equal(HttpStatusCode.BadRequest, (await Put(Req(from: "sem-arroba"))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await Put(Req(port: 0))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await Put(Req(port: 70000))).StatusCode);
    }

    [Fact]
    public async Task Disabled_AllowsAPartialAccount()
    {
        Assert.Equal(HttpStatusCode.OK, (await Put(Req(enabled: false, host: "", from: "", password: null))).StatusCode);
        Assert.False((await GetAsync()).Enabled);
    }

    [Fact]
    public async Task Test_SendsWithTheFormData_AndFallsBackToTheStoredPassword()
    {
        await Put(Req(password: "guardada-999"));

        var r = await _client.PostAsJsonAsync("/api/settings/notifications/test", new TestEmailRequest(Req(password: "", host: "smtp.teste.com", from: "noreply@teste.com"), "destino@exemplo.com"), J);

        var body = (await r.Content.ReadFromJsonAsync<TestEmailResponse>(J))!;
        Assert.True(body.Sent, body.Message);
        Assert.Equal("smtp.teste.com", _email.LastAccount!.Host);
        Assert.Equal("guardada-999", _email.LastAccount.Password);
        Assert.Equal("noreply@teste.com", _email.LastAccount.FromEmail);
        Assert.Equal("destino@exemplo.com", _email.LastMessage!.To);
        Assert.Contains("Teste de notificação", _email.LastMessage.Subject);
    }

    [Fact]
    public async Task Test_UsesTheTypedPassword_WhenGiven()
    {
        await Put(Req(password: "guardada-999"));

        await _client.PostAsJsonAsync("/api/settings/notifications/test", new TestEmailRequest(Req(password: "nova-111"), "a@b.com"), J);

        Assert.Equal("nova-111", _email.LastAccount!.Password);
    }

    [Fact]
    public async Task Test_ReportsTheSendFailureWithoutBreaking()
    {
        _email.Fail = "O servidor recusou o usuário ou a senha.";

        var r = await _client.PostAsJsonAsync("/api/settings/notifications/test", new TestEmailRequest(Req(), "a@b.com"), J);

        Assert.Equal(HttpStatusCode.OK, r.StatusCode);
        var body = (await r.Content.ReadFromJsonAsync<TestEmailResponse>(J))!;
        Assert.False(body.Sent);
        Assert.Contains("recusou", body.Message);
        _email.Fail = null;
    }

    [Fact]
    public async Task Test_ValidatesTheRecipientAndTheAccount()
    {
        Assert.Equal(HttpStatusCode.BadRequest, (await _client.PostAsJsonAsync("/api/settings/notifications/test", new TestEmailRequest(Req(), "invalido"), J)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await _client.PostAsJsonAsync("/api/settings/notifications/test", new TestEmailRequest(Req(host: ""), "a@b.com"), J)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await _client.PostAsJsonAsync("/api/settings/notifications/test", new TestEmailRequest(Req(enabled: false, from: ""), "a@b.com"), J)).StatusCode);
    }
}
