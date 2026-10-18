using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Kronyx.Application.Ai;
using Kronyx.Domain.Ai;

namespace Kronyx.Tests.Api;

public class AiAccountsApiTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private static readonly JsonSerializerOptions J = new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } };
    private readonly HttpClient _client = factory.CreateAuthenticatedClient();
    private const string Url = "/api/settings/ai/accounts";

    private Task<HttpResponseMessage> Post(AiAccountRequest r) => _client.PostAsJsonAsync(Url, r, J);

    [Fact]
    public async Task RequiresToken()
        => Assert.Equal(HttpStatusCode.Unauthorized, (await factory.CreateClient().GetAsync(Url)).StatusCode);

    [Fact]
    public async Task Create_NeverReturnsKey_AndKeepsItOnUpdateWithBlankKey()
    {
        var created = await (await Post(new("OpenAI produção", AiProvider.OpenAI, "gpt-4o", null, "sk-secret-1234567890abcd", true, false))).Content.ReadFromJsonAsync<AiAccountResponse>(J);
        Assert.True(created!.HasApiKey);
        Assert.Equal("…abcd", created.ApiKeyHint);
        var raw = await (await _client.GetAsync(Url)).Content.ReadAsStringAsync();
        Assert.DoesNotContain("sk-secret", raw);

        var updated = await _client.PutAsJsonAsync($"{Url}/{created.Id}", new AiAccountRequest("OpenAI renomeada", AiProvider.OpenAI, "gpt-4o-mini", null, "", true, false), J);
        Assert.True(updated.IsSuccessStatusCode);
        var again = await updated.Content.ReadFromJsonAsync<AiAccountResponse>(J);
        Assert.True(again!.HasApiKey);
        Assert.Equal("…abcd", again.ApiKeyHint);
        Assert.Equal("OpenAI renomeada", again.Name);
    }

    [Fact]
    public async Task Cloud_RequiresKey_Local_RequiresUrl_ButNotKey()
    {
        Assert.Equal(HttpStatusCode.BadRequest, (await Post(new("Sem chave", AiProvider.Anthropic, null, null, null, true, false))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await Post(new("Local sem url", AiProvider.Ollama, "llama3", null, null, true, false))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await Post(new("Url inválida", AiProvider.Ollama, "llama3", "ftp://x", null, true, false))).StatusCode);
        var local = await Post(new("Ollama local", AiProvider.Ollama, "llama3", "http://localhost:11434/", null, true, false));
        Assert.Equal(HttpStatusCode.Created, local.StatusCode);
        var body = await local.Content.ReadFromJsonAsync<AiAccountResponse>(J);
        Assert.True(body!.IsLocal);
        Assert.False(body.HasApiKey);
        Assert.Equal("http://localhost:11434", body.BaseUrl);
    }

    [Fact]
    public async Task OnlyOneDefault_AndFirstActiveBecomesDefault()
    {
        var a = await (await Post(new("Padrão A", AiProvider.Mistral, null, null, "key-aaaa", true, false))).Content.ReadFromJsonAsync<AiAccountResponse>(J);
        var b = await (await Post(new("Padrão B", AiProvider.Groq, null, null, "key-bbbb", true, true))).Content.ReadFromJsonAsync<AiAccountResponse>(J);
        Assert.True(b!.IsDefault);
        var list = await _client.GetFromJsonAsync<List<AiAccountResponse>>(Url, J);
        Assert.Single(list!, x => x.IsDefault);
        Assert.False(list!.Single(x => x.Id == a!.Id).IsDefault);
    }

    [Fact]
    public async Task Test_ReportsFailureForUnreachableServer_AndDelete_Works()
    {
        var acc = await (await Post(new("Fora do ar", AiProvider.LmStudio, "x", "http://127.0.0.1:1", null, true, false))).Content.ReadFromJsonAsync<AiAccountResponse>(J);
        var result = await (await _client.PostAsync($"{Url}/{acc!.Id}/test", null)).Content.ReadFromJsonAsync<AiTestResult>(J);
        Assert.False(result!.Ok);
        Assert.Equal(HttpStatusCode.NoContent, (await _client.DeleteAsync($"{Url}/{acc.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _client.DeleteAsync($"{Url}/{acc.Id}")).StatusCode);
    }

    [Fact]
    public async Task Subscription_NeedsNoKey_ButOnlyForProvidersWithCli()
    {
        var ok = await Post(new("Claude Code (assinatura)", AiProvider.Anthropic, null, null, "ignorada", true, false, AiAuthMode.Subscription));
        Assert.Equal(HttpStatusCode.Created, ok.StatusCode);
        var acc = await ok.Content.ReadFromJsonAsync<AiAccountResponse>(J);
        Assert.Equal(AiAuthMode.Subscription, acc!.AuthMode);
        Assert.False(acc.HasApiKey);
        Assert.Null(acc.ApiKeyHint);

        Assert.Equal(HttpStatusCode.BadRequest, (await Post(new("Mistral assinatura", AiProvider.Mistral, null, null, null, true, false, AiAuthMode.Subscription))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await Post(new("Ollama assinatura", AiProvider.Ollama, null, "http://x", null, true, false, AiAuthMode.Subscription))).StatusCode);
    }

    [Fact]
    public async Task SwitchingFromSubscriptionToApiKey_RequiresAKey()
    {
        var acc = await (await Post(new("Alternar", AiProvider.OpenAI, null, null, null, true, false, AiAuthMode.Subscription))).Content.ReadFromJsonAsync<AiAccountResponse>(J);
        var bad = await _client.PutAsJsonAsync($"{Url}/{acc!.Id}", new AiAccountRequest("Alternar", AiProvider.OpenAI, null, null, null, true, false, AiAuthMode.ApiKey), J);
        Assert.Equal(HttpStatusCode.BadRequest, bad.StatusCode);
        var good = await _client.PutAsJsonAsync($"{Url}/{acc.Id}", new AiAccountRequest("Alternar", AiProvider.OpenAI, null, null, "sk-nova-chave-9999", true, false, AiAuthMode.ApiKey), J);
        var body = await good.Content.ReadFromJsonAsync<AiAccountResponse>(J);
        Assert.Equal(AiAuthMode.ApiKey, body!.AuthMode);
        Assert.Equal("…9999", body.ApiKeyHint);
    }

    [Fact]
    public async Task CliStatus_ListsTheThreeSubscriptionClis()
    {
        var status = await _client.GetFromJsonAsync<List<AiCliStatus>>("/api/settings/ai/cli-status", J);
        Assert.Equal(new[] { "claude", "codex", "gemini" }, status!.Select(s => s.Command).OrderBy(c => c));
        Assert.Equal(HttpStatusCode.Unauthorized, (await factory.CreateClient().GetAsync("/api/settings/ai/cli-status")).StatusCode);
    }

    [Fact]
    public async Task Models_Subscription_ReturnsSuggestionsWithAccountDefaultFirst()
    {
        var acc = await (await Post(new("Claude assinatura", AiProvider.Anthropic, "meu-modelo", null, null, true, false, AiAuthMode.Subscription))).Content.ReadFromJsonAsync<AiAccountResponse>(J);
        var r = await _client.GetFromJsonAsync<AiModelsResponse>($"{Url}/{acc!.Id}/models", J);
        Assert.Equal("cli", r!.Source);
        Assert.Equal("meu-modelo", r.Models[0]);
        Assert.Contains("claude-sonnet-5-5", r.Models);
    }

    [Fact]
    public async Task Models_UnreachableServer_FallsBackToTheAccountDefault()
    {
        var acc = await (await Post(new("Local fora do ar", AiProvider.Ollama, "llama3", "http://127.0.0.1:1", null, true, false))).Content.ReadFromJsonAsync<AiAccountResponse>(J);
        var r = await _client.GetFromJsonAsync<AiModelsResponse>($"{Url}/{acc!.Id}/models", J);
        Assert.Equal("fallback", r!.Source);
        Assert.Equal(["llama3"], r.Models);
        Assert.False(string.IsNullOrEmpty(r.Message));
    }
}
