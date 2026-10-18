using System.ComponentModel;
using System.Diagnostics;
using System.Text.Json;
using Kronyx.Application.Ai;
using Kronyx.Domain.Ai;

namespace Kronyx.Infrastructure.Ai;

/// <summary>Chama o endpoint de listagem de modelos de cada provedor para validar endereço e chave.</summary>
public class HttpAiConnectionTester(AiCliTools tools) : IAiConnectionTester
{
    // Um único HttpClient reaproveita conexões; o limite de tempo é aplicado por chamada.
    private static readonly HttpClient Http = new() { Timeout = Timeout.InfiniteTimeSpan };

    public async Task<AiTestResult> TestAsync(AiProvider provider, AiAuthMode authMode, string? baseUrl, string? apiKey, CancellationToken ct = default)
    {
        if (authMode == AiAuthMode.Subscription) return await TestCliAsync(provider, ct);
        var sw = Stopwatch.StartNew();
        try
        {
            using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            cts.CancelAfter(TimeSpan.FromSeconds(10));
            using var request = BuildRequest(provider, baseUrl, apiKey);
            using var response = await Http.SendAsync(request, cts.Token);
            var body = await response.Content.ReadAsStringAsync(cts.Token);
            if (!response.IsSuccessStatusCode)
                return new(false, response.StatusCode is System.Net.HttpStatusCode.Unauthorized or System.Net.HttpStatusCode.Forbidden
                    ? "Chave de API recusada pelo provedor." : $"O provedor respondeu {(int)response.StatusCode} {response.ReasonPhrase}.", (int)sw.ElapsedMilliseconds, []);
            var models = ParseModels(body);
            return new(true, models.Count > 0 ? $"Conexão estabelecida · {models.Count} modelos disponíveis." : "Conexão estabelecida.", (int)sw.ElapsedMilliseconds, models.Take(300).ToList());
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            return new(false, "Tempo esgotado (10 s) ao conectar.", (int)sw.ElapsedMilliseconds, []);
        }
        catch (HttpRequestException e)
        {
            return new(false, $"Não foi possível conectar: {e.Message}", (int)sw.ElapsedMilliseconds, []);
        }
    }

    // ---- assinatura: executa o CLI oficial do provedor, já autenticado pelo usuário no servidor ----

    public async Task<IReadOnlyList<AiCliStatus>> CliStatusAsync(CancellationToken ct = default)
    {
        var providers = new[] { AiProvider.Anthropic, AiProvider.OpenAI, AiProvider.Gemini };
        return await Task.WhenAll(providers.Select(async p =>
        {
            var cli = tools.CliFor(p)!.Value;
            try
            {
                var r = await AiCliTools.RunAsync(cli.Command, cli.Version, TimeSpan.FromSeconds(15), ct);
                var login = r.ExitCode == 0 ? await tools.LoginStateAsync(p, ct) : (LoggedIn: false, Account: (string?)null);
                return new AiCliStatus(p, cli.Command, r.ExitCode == 0, r.ExitCode == 0 ? AiCliTools.FirstLine(r.Output) : null, login.LoggedIn, login.Account);
            }
            catch (Win32Exception) { return new AiCliStatus(p, cli.Command, false, null, false, null); }
            catch (TimeoutException) { return new AiCliStatus(p, cli.Command, false, null, false, null); }
        }));
    }

    private async Task<AiTestResult> TestCliAsync(AiProvider provider, CancellationToken ct)
    {
        var sw = Stopwatch.StartNew();
        if (tools.CliFor(provider) is not { } cli) return new(false, "Este provedor não tem CLI para uso por assinatura.", 0, []);
        try
        {
            var version = await AiCliTools.RunAsync(cli.Command, cli.Version, TimeSpan.FromSeconds(15), ct);
            if (version.ExitCode != 0)
                return new(false, $"O CLI '{cli.Command}' respondeu com erro: {AiCliTools.FirstLine(version.Error ?? version.Output)}", (int)sw.ElapsedMilliseconds, []);
            var ask = await AiCliTools.RunAsync(cli.Command, cli.Ask, TimeSpan.FromSeconds(60), ct);
            var elapsed = (int)sw.ElapsedMilliseconds;
            if (ask.ExitCode != 0)
                return new(false, $"CLI encontrado ({AiCliTools.FirstLine(version.Output)}), mas a chamada falhou — confira se o login da assinatura foi feito neste ambiente: {AiCliTools.FirstLine(ask.Error ?? ask.Output)}", elapsed, []);
            return new(true, $"Assinatura em uso via CLI ({AiCliTools.FirstLine(version.Output)}).", elapsed, []);
        }
        catch (Win32Exception)
        {
            return new(false, $"CLI '{cli.Command}' não encontrado no servidor da API. Instale-o e faça login com sua assinatura no mesmo ambiente em que a API roda.", (int)sw.ElapsedMilliseconds, []);
        }
        catch (TimeoutException)
        {
            return new(false, "O CLI não respondeu a tempo. Verifique se o login está ativo (um CLI deslogado costuma ficar aguardando).", (int)sw.ElapsedMilliseconds, []);
        }
    }

    private static HttpRequestMessage BuildRequest(AiProvider provider, string? baseUrl, string? key)
    {
        var root = baseUrl?.TrimEnd('/');
        switch (provider)
        {
            case AiProvider.Anthropic:
                var a = new HttpRequestMessage(HttpMethod.Get, (root ?? "https://api.anthropic.com") + "/v1/models");
                a.Headers.Add("x-api-key", key);
                a.Headers.Add("anthropic-version", "2023-06-01");
                return a;
            case AiProvider.Gemini:
                return new HttpRequestMessage(HttpMethod.Get, (root ?? "https://generativelanguage.googleapis.com") + "/v1beta/models?key=" + Uri.EscapeDataString(key ?? ""));
            case AiProvider.AzureOpenAI:
                var az = new HttpRequestMessage(HttpMethod.Get, root + "/openai/models?api-version=2024-10-21");
                az.Headers.Add("api-key", key);
                return az;
            case AiProvider.Ollama:
                return new HttpRequestMessage(HttpMethod.Get, root + "/api/tags");
            default:
                var url = provider switch
                {
                    AiProvider.OpenAI => (root ?? "https://api.openai.com") + "/v1/models",
                    AiProvider.Mistral => (root ?? "https://api.mistral.ai") + "/v1/models",
                    AiProvider.Groq => (root ?? "https://api.groq.com/openai") + "/v1/models",
                    AiProvider.DeepSeek => (root ?? "https://api.deepseek.com") + "/models",
                    _ => root + "/v1/models", // LM Studio e servidores compatíveis com a API da OpenAI
                };
                var r = new HttpRequestMessage(HttpMethod.Get, url);
                if (!string.IsNullOrEmpty(key)) r.Headers.Authorization = new("Bearer", key);
                return r;
        }
    }

    private static List<string> ParseModels(string json)
    {
        try
        {
            using var doc = JsonDocument.Parse(json);
            var list = new List<string>();
            foreach (var prop in new[] { "data", "models" })
            {
                if (!doc.RootElement.TryGetProperty(prop, out var arr) || arr.ValueKind != JsonValueKind.Array) continue;
                foreach (var item in arr.EnumerateArray())
                {
                    var name = item.TryGetProperty("id", out var id) ? id.GetString() : item.TryGetProperty("name", out var n) ? n.GetString() : null;
                    if (!string.IsNullOrEmpty(name)) list.Add(name.StartsWith("models/") ? name[7..] : name);
                }
            }
            return list;
        }
        catch (JsonException) { return []; }
    }
}
