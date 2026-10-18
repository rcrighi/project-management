using System.ComponentModel;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Kronyx.Application.Ai.Assistant;
using Kronyx.Domain.Ai;
using Kronyx.Domain.Common;

namespace Kronyx.Infrastructure.Ai;

/// <summary>Envia o pedido ao modelo: API do provedor, servidor local compatível, ou o CLI oficial da assinatura.</summary>
public class AiCompletionClient(AiCliTools tools) : IAiCompletion
{
    private static readonly HttpClient Http = new() { Timeout = Timeout.InfiniteTimeSpan };
    private static readonly TimeSpan ApiTimeout = TimeSpan.FromMinutes(3);
    private static readonly TimeSpan CliTimeout = TimeSpan.FromMinutes(4);

    public async Task<string> CompleteAsync(AiCompletionRequest r, CancellationToken ct = default)
    {
        var text = r.AuthMode == AiAuthMode.Subscription ? await ViaCliAsync(r, ct) : await ViaApiAsync(r, ct);
        if (string.IsNullOrWhiteSpace(text)) throw new DomainException("O modelo não devolveu conteúdo. Tente novamente ou escolha outro modelo.");
        return text.Trim();
    }

    // ---- CLI (assinatura) ----

    private async Task<string> ViaCliAsync(AiCompletionRequest r, CancellationToken ct)
    {
        var cmd = tools.CommandFor(r.Provider);
        var model = string.IsNullOrWhiteSpace(r.Model) ? null : r.Model;
        var prompt = $"{r.System}\n\n---\n\n{r.User}";
        string[] args = r.Provider switch
        {
            // Sem ferramentas: o assistente só deve responder com o texto recebido.
            AiProvider.Anthropic => ["-p", .. model is null ? [] : new[] { "--model", model }, "--disallowedTools", "Bash", "Edit", "Write", "NotebookEdit", "WebFetch", "WebSearch", "Read", "Glob", "Grep"],
            AiProvider.OpenAI => ["exec", "--skip-git-repo-check", "--ephemeral", "-s", "read-only", .. model is null ? [] : new[] { "-m", model }],
            AiProvider.Gemini => [.. model is null ? [] : new[] { "-m", model }, "-p", "Siga as instruções recebidas e responda apenas com o resultado."],
            _ => throw new DomainException("Este provedor não oferece uso por assinatura."),
        };
        try
        {
            var result = await AiCliTools.RunWithInputAsync(cmd, args, prompt, CliTimeout, ct);
            if (result.ExitCode != 0)
                throw new DomainException($"O CLI falhou ({AiCliTools.FirstLine(result.Error ?? result.Output)}). Confira se a conta está conectada em Configurações → IA.");
            return result.Output;
        }
        catch (Win32Exception) { throw new DomainException($"CLI '{cmd}' não encontrado no servidor da API."); }
        catch (TimeoutException) { throw new DomainException("O CLI demorou demais para responder (mais de 4 minutos)."); }
    }

    // ---- API ----

    private async Task<string> ViaApiAsync(AiCompletionRequest r, CancellationToken ct)
    {
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        cts.CancelAfter(ApiTimeout);
        using var request = BuildRequest(r);
        try
        {
            using var response = await Http.SendAsync(request, cts.Token);
            var body = await response.Content.ReadAsStringAsync(cts.Token);
            if (!response.IsSuccessStatusCode) throw new DomainException($"O provedor recusou o pedido ({(int)response.StatusCode}): {ErrorText(body)}");
            return Extract(r.Provider, body);
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested) { throw new DomainException("O provedor demorou demais para responder (mais de 3 minutos)."); }
        catch (HttpRequestException e) { throw new DomainException($"Não foi possível conectar ao provedor: {e.Message}"); }
    }

    private static HttpRequestMessage BuildRequest(AiCompletionRequest r)
    {
        var root = r.BaseUrl?.TrimEnd('/');
        var model = r.Model ?? throw new DomainException("Escolha o modelo que será usado.");
        // Corpo completo (com Content-Length): alguns servidores locais e proxies não aceitam envio em partes.
        HttpRequestMessage Post(string url, JsonNode body) => new(HttpMethod.Post, url) { Content = new StringContent(body.ToJsonString(), Encoding.UTF8, "application/json") };
        var messages = new JsonArray { new JsonObject { ["role"] = "system", ["content"] = r.System }, new JsonObject { ["role"] = "user", ["content"] = r.User } };

        switch (r.Provider)
        {
            case AiProvider.Anthropic:
                var a = Post((root ?? "https://api.anthropic.com") + "/v1/messages", new JsonObject
                {
                    ["model"] = model, ["max_tokens"] = 8192, ["system"] = r.System,
                    ["messages"] = new JsonArray { new JsonObject { ["role"] = "user", ["content"] = r.User } },
                });
                a.Headers.Add("x-api-key", r.ApiKey);
                a.Headers.Add("anthropic-version", "2023-06-01");
                return a;
            case AiProvider.Gemini:
                var name = model.StartsWith("models/") ? model : "models/" + model;
                var g = Post($"{root ?? "https://generativelanguage.googleapis.com"}/v1beta/{name}:generateContent", new JsonObject
                {
                    ["systemInstruction"] = new JsonObject { ["parts"] = new JsonArray { new JsonObject { ["text"] = r.System } } },
                    ["contents"] = new JsonArray { new JsonObject { ["role"] = "user", ["parts"] = new JsonArray { new JsonObject { ["text"] = r.User } } } },
                });
                g.Headers.Add("x-goog-api-key", r.ApiKey); // no cabeçalho: a chave não vai para logs de URL
                return g;
            case AiProvider.AzureOpenAI:
                var az = Post($"{root}/openai/deployments/{Uri.EscapeDataString(model)}/chat/completions?api-version=2024-10-21", new JsonObject { ["messages"] = messages });
                az.Headers.Add("api-key", r.ApiKey);
                return az;
            case AiProvider.Ollama:
                return Post(root + "/api/chat", new JsonObject { ["model"] = model, ["stream"] = false, ["messages"] = messages });
            default:
                var url = r.Provider switch
                {
                    AiProvider.OpenAI => (root ?? "https://api.openai.com") + "/v1/chat/completions",
                    AiProvider.Mistral => (root ?? "https://api.mistral.ai") + "/v1/chat/completions",
                    AiProvider.Groq => (root ?? "https://api.groq.com/openai") + "/v1/chat/completions",
                    AiProvider.DeepSeek => (root ?? "https://api.deepseek.com") + "/chat/completions",
                    _ => root + "/v1/chat/completions", // LM Studio e servidores compatíveis com a API da OpenAI
                };
                var o = Post(url, new JsonObject { ["model"] = model, ["messages"] = messages });
                if (!string.IsNullOrEmpty(r.ApiKey)) o.Headers.Authorization = new("Bearer", r.ApiKey);
                return o;
        }
    }

    private static string Extract(AiProvider provider, string body)
    {
        try
        {
            using var doc = JsonDocument.Parse(body);
            var root = doc.RootElement;
            switch (provider)
            {
                case AiProvider.Anthropic:
                    return string.Concat(root.GetProperty("content").EnumerateArray().Where(c => c.TryGetProperty("text", out _)).Select(c => c.GetProperty("text").GetString()));
                case AiProvider.Gemini:
                    return string.Concat(root.GetProperty("candidates")[0].GetProperty("content").GetProperty("parts").EnumerateArray().Select(p => p.TryGetProperty("text", out var t) ? t.GetString() : null));
                case AiProvider.Ollama:
                    return root.GetProperty("message").GetProperty("content").GetString() ?? "";
                default:
                    return root.GetProperty("choices")[0].GetProperty("message").GetProperty("content").GetString() ?? "";
            }
        }
        catch (Exception e) when (e is JsonException or KeyNotFoundException or InvalidOperationException or IndexOutOfRangeException)
        {
            throw new DomainException("Resposta do provedor em formato inesperado.");
        }
    }

    private static string ErrorText(string body)
    {
        try
        {
            using var doc = JsonDocument.Parse(body);
            var root = doc.RootElement;
            if (root.TryGetProperty("error", out var err))
                return err.ValueKind == JsonValueKind.String ? err.GetString()! : err.TryGetProperty("message", out var m) ? m.GetString() ?? body : body;
        }
        catch (JsonException) { }
        var flat = body.Replace('\n', ' ').Trim();
        return flat.Length > 300 ? flat[..300] + "…" : flat;
    }
}
