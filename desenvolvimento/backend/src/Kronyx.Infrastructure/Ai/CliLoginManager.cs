using System.Collections.Concurrent;
using System.ComponentModel;
using System.Diagnostics;
using System.Text;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Kronyx.Application.Ai;
using Kronyx.Application.Common;
using Kronyx.Domain.Ai;
using Kronyx.Domain.Common;
using Microsoft.Extensions.Logging;

namespace Kronyx.Infrastructure.Ai;

/// <summary>
/// Conduz o login dos CLIs oficiais: inicia o processo de login, captura o link de autorização (e o código do
/// dispositivo, no Codex), e repassa ao CLI o código que o usuário colou. As credenciais ficam com o próprio CLI
/// (volume persistente); o Kronyx nunca lê nem guarda o token.
/// </summary>
public sealed partial class CliLoginManager(AiCliTools tools, ILogger<CliLoginManager> logger) : IAiCliLogin, IDisposable
{
    private static readonly TimeSpan SessionLifetime = TimeSpan.FromMinutes(15);
    private static readonly TimeSpan CodeVerifyTimeout = TimeSpan.FromSeconds(60);
    private readonly ConcurrentDictionary<Guid, Session> _sessions = new();

    [GeneratedRegex(@"\x1b\[[0-9;?<>=]*[ -/]*[@-~]|\x1b[()][0-9A-B]|\x1b[=>]|\r")] private static partial Regex Ansi();
    [GeneratedRegex(@"https://[^\s\x1b""'<>]+")] private static partial Regex Url();
    [GeneratedRegex(@"\b[A-Z0-9]{4}-[A-Z0-9]{4,6}\b")] private static partial Regex DeviceCode();

    private sealed class Session(Guid id, AiProvider provider)
    {
        public Guid Id { get; } = id;
        public AiProvider Provider { get; } = provider;
        public Process? Process;
        public readonly StringBuilder Output = new();
        public AiLoginState State = AiLoginState.Starting;
        public string? Url, DeviceCode, Message;
        public bool NeedsCode;
        public DateTime StartedAt = DateTime.UtcNow;
        public DateTime? FinishedAt;
        public CancellationTokenSource Cts = new();
        public string? DebugFile;
        public readonly object Gate = new();
    }

    public AiLoginStatus Start(AiProvider provider)
    {
        if (!AiProviders.SupportsSubscription(provider)) throw new DomainException("Este provedor não oferece login por assinatura.");
        Sweep();
        foreach (var old in _sessions.Values.Where(s => s.Provider == provider && s.FinishedAt is null)) Cancel(old.Id); // uma tentativa por vez
        var session = new Session(Guid.NewGuid(), provider);
        _sessions[session.Id] = session;
        try
        {
            Launch(session);
        }
        catch (Win32Exception)
        {
            Finish(session, AiLoginState.Failed, $"CLI '{tools.CommandFor(provider)}' não encontrado no servidor da API.");
        }
        return ToStatus(session);
    }

    public AiLoginStatus? Get(Guid id) => _sessions.TryGetValue(id, out var s) ? ToStatus(s) : null;

    public async Task<AiLoginStatus> SubmitCodeAsync(Guid id, string code)
    {
        var s = _sessions.TryGetValue(id, out var found) ? found : throw new NotFoundException("Tentativa de login não encontrada ou expirada.");
        var clean = new string((code ?? string.Empty).Where(c => !char.IsControl(c)).ToArray()).Trim();
        if (clean.Length is 0 or > 1024) throw new DomainException("Cole o código exibido após autorizar o acesso.");
        if (s.Provider == AiProvider.Anthropic) clean = CompleteClaudeCode(s, clean);
        lock (s.Gate)
        {
            if (s.State != AiLoginState.WaitingBrowser || !s.NeedsCode) throw new DomainException("Esta tentativa de login não está aguardando um código.");
            s.State = AiLoginState.Verifying;
            s.Message = "Verificando o código…";
        }
        try
        {
            await s.Process!.StandardInput.WriteLineAsync(clean);
            await s.Process.StandardInput.FlushAsync();
        }
        catch (Exception e) when (e is IOException or InvalidOperationException)
        {
            Finish(s, AiLoginState.Failed, "O processo de login já foi encerrado. Inicie novamente.");
            return ToStatus(s);
        }
        _ = Task.Run(() => WatchAfterCodeAsync(s));
        return ToStatus(s);
    }

    /// <summary>
    /// A página da Anthropic mostra o código como "código#estado". Um duplo clique copia só a primeira parte, e o CLI
    /// não valida o estado (apenas a Anthropic recusa, com um 400 genérico). Aqui completamos o estado da própria
    /// tentativa e barramos códigos de outra tentativa antes de gastar o código, que só vale uma vez.
    /// </summary>
    private static string CompleteClaudeCode(Session s, string pasted)
    {
        var expected = s.Url is null ? null : System.Web.HttpUtility.ParseQueryString(new Uri(s.Url).Query)["state"];
        if (string.IsNullOrEmpty(expected)) return pasted;
        var parts = pasted.Split('#', 2);
        if (parts[0].Length == 0) throw new DomainException("Cole o código completo exibido pela página de login.");
        if (parts.Length == 1 || parts[1].Length == 0) return parts[0] + "#" + expected;
        if (parts[1] != expected)
            throw new DomainException("Este código é de outra tentativa de login. Use o código da página aberta pelo botão desta janela, ou clique em \"Tentar novamente\" para gerar um novo link.");
        return pasted;
    }

    public void Cancel(Guid id)
    {
        if (!_sessions.TryGetValue(id, out var s)) return;
        if (s.FinishedAt is null) Finish(s, AiLoginState.Cancelled, "Login cancelado.");
    }

    public Task LogoutAsync(AiProvider provider, CancellationToken ct = default) => tools.LogoutAsync(provider, ct);

    // ---- processo ----

    private void Launch(Session s)
    {
        var info = new ProcessStartInfo { RedirectStandardInput = true, RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false, CreateNoWindow = true };
        void Args(params string[] a) { foreach (var x in a) info.ArgumentList.Add(x); }
        switch (s.Provider)
        {
            case AiProvider.Anthropic:
                // O arquivo de depuração do CLI revela qual chamada HTTP falhou (usado só para o diagnóstico de erros).
                s.DebugFile = Path.Combine(Path.GetTempPath(), $"kronyx-claude-{s.Id:N}.log");
                info.FileName = tools.CommandFor(s.Provider); Args("--debug-file", s.DebugFile, "auth", "login");
                break;
            case AiProvider.OpenAI:
                info.FileName = tools.CommandFor(s.Provider); Args("login", "--device-auth");
                break;
            case AiProvider.Gemini:
                // O Gemini CLI só inicia o login num terminal: `script` fornece um pseudo-terminal.
                EnsureGeminiOAuthSelected();
                info.FileName = "script"; Args("-qfc", tools.CommandFor(s.Provider), "/dev/null");
                info.Environment["NO_BROWSER"] = "true";
                info.Environment["TERM"] = "xterm";
                break;
        }
        s.Process = Process.Start(info) ?? throw new Win32Exception("Não foi possível iniciar o processo.");
        _ = Task.Run(() => PumpAsync(s, s.Process.StandardOutput));
        _ = Task.Run(() => PumpAsync(s, s.Process.StandardError));
        _ = Task.Run(() => WatchProcessAsync(s));
        _ = Task.Delay(SessionLifetime).ContinueWith(_ => { if (s.FinishedAt is null) Finish(s, AiLoginState.Failed, "Tempo esgotado. Inicie o login novamente."); });
    }

    /// <summary>Marca "Login com Google" como método de autenticação do Gemini CLI, preservando o restante das configurações.</summary>
    private static void EnsureGeminiOAuthSelected()
    {
        var path = Path.Combine(AiCliTools.Home, ".gemini", "settings.json");
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        JsonObject root;
        try { root = File.Exists(path) ? JsonNode.Parse(File.ReadAllText(path)) as JsonObject ?? new() : new(); }
        catch (System.Text.Json.JsonException) { root = new(); }
        var security = root["security"] as JsonObject ?? new();
        var auth = security["auth"] as JsonObject ?? new();
        auth["selectedType"] = "oauth-personal";
        security["auth"] = auth;
        root["security"] = security;
        File.WriteAllText(path, root.ToJsonString(new() { WriteIndented = true }));
    }

    private async Task PumpAsync(Session s, StreamReader reader)
    {
        var buffer = new char[1024];
        try
        {
            int n;
            while ((n = await reader.ReadAsync(buffer)) > 0)
            {
                lock (s.Gate)
                {
                    s.Output.Append(buffer, 0, n);
                    if (s.Output.Length > 20_000) s.Output.Remove(0, s.Output.Length - 20_000);
                    Parse(s);
                }
            }
        }
        catch (Exception e) when (e is IOException or ObjectDisposedException or InvalidOperationException) { }
    }

    private static void Parse(Session s)
    {
        if (s.FinishedAt is not null) return;
        var text = Ansi().Replace(s.Output.ToString(), string.Empty);
        if (s.Url is null && Url().Match(text) is { Success: true } u) s.Url = u.Value.TrimEnd('.', ',', ')');
        if (s.Provider == AiProvider.OpenAI && s.DeviceCode is null && s.Url is not null && DeviceCode().Match(text) is { Success: true } c)
            s.DeviceCode = c.Value;
        s.NeedsCode = s.Provider != AiProvider.OpenAI && s.Url is not null;
        // Só vira "aguardando o navegador" quando há tudo o que o usuário precisa (no Codex, link e código do dispositivo).
        var ready = s.Url is not null && (s.Provider != AiProvider.OpenAI || s.DeviceCode is not null);
        if (ready && s.State == AiLoginState.Starting) s.State = AiLoginState.WaitingBrowser;
    }

    private async Task WatchProcessAsync(Session s)
    {
        try
        {
            await s.Process!.WaitForExitAsync();
            await Task.Delay(200); // deixa os leitores esvaziarem o buffer
        }
        catch (InvalidOperationException) { return; }
        if (s.FinishedAt is not null) return;
        if (s.Provider == AiProvider.Gemini) return; // o Gemini não sai sozinho: ver WatchAfterCodeAsync
        if (s.Process!.ExitCode == 0) Finish(s, AiLoginState.Completed, "Conta conectada.");
        else Finish(s, AiLoginState.Failed, FailureMessage(s));
    }

    /// <summary>Depois de enviado o código, espera o CLI gravar as credenciais (ou falhar).</summary>
    private async Task WatchAfterCodeAsync(Session s)
    {
        var until = DateTime.UtcNow + CodeVerifyTimeout;
        var startedAt = s.StartedAt;
        while (DateTime.UtcNow < until && s.FinishedAt is null)
        {
            await Task.Delay(1000);
            if (s.Provider == AiProvider.Gemini)
            {
                if (File.Exists(AiCliTools.GeminiCredentials) && File.GetLastWriteTimeUtc(AiCliTools.GeminiCredentials) >= startedAt) { Finish(s, AiLoginState.Completed, "Conta conectada."); return; }
            }
            else if (s.Process is { HasExited: true }) return; // WatchProcessAsync decide
        }
        if (s.FinishedAt is null) Finish(s, AiLoginState.Failed, "Código recusado ou expirado. Inicie o login novamente e use o código mais recente.");
    }

    [GeneratedRegex(@"\[url=(https://[^,\]\s]+),status=(\d{3})\]")] private static partial Regex HttpFailure();

    /// <summary>Chamadas HTTP que falharam durante o login (só endereço sem parâmetros e status; nunca códigos ou tokens).</summary>
    private static string? HttpDiagnostics(Session s)
    {
        if (s.DebugFile is null || !File.Exists(s.DebugFile)) return null;
        try
        {
            var found = HttpFailure().Matches(File.ReadAllText(s.DebugFile)).Select(m => $"{m.Groups[1].Value.Split('?')[0]} → {m.Groups[2].Value}").Distinct().ToList();
            return found.Count == 0 ? null : string.Join("; ", found);
        }
        catch (IOException) { return null; }
    }

    private string FailureMessage(Session s)
    {
        var detail = LastLine(s);
        var http = HttpDiagnostics(s);
        if (http is not null) logger.LogWarning("Login {Provider} falhou: {Detail} | chamadas: {Http}", s.Provider, detail, http);
        if (s.Provider == AiProvider.Anthropic && http is not null && !detail.Contains("status code 400", StringComparison.OrdinalIgnoreCase))
            return $"A Anthropic recusou o login ({http}). Clique em \"Tentar novamente\" e refaça a autorização desde o início.";
        if (s.Provider == AiProvider.Anthropic && detail.Contains("status code 400", StringComparison.OrdinalIgnoreCase))
            return $"A Anthropic recusou o código (erro 400{(http is null ? "" : $": {http}")}). Códigos valem uma única vez e só para o link da própria tentativa: clique em \"Tentar novamente\", autorize na nova página aberta e cole o código completo.";
        return "O login não foi concluído: " + detail;
    }

    private static string LastLine(Session s)
    {
        var lines = Ansi().Replace(s.Output.ToString(), string.Empty).Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        return lines.Length == 0 ? "sem detalhes" : lines[^1].Length > 200 ? lines[^1][..200] + "…" : lines[^1];
    }

    private void Finish(Session s, AiLoginState state, string message)
    {
        lock (s.Gate)
        {
            if (s.FinishedAt is not null) return;
            s.State = state;
            s.Message = message;
            s.NeedsCode = false;
            s.FinishedAt = DateTime.UtcNow;
        }
        if (s.DebugFile is not null) { try { File.Delete(s.DebugFile); } catch (IOException) { } }
        try { if (s.Process is { HasExited: false } p) p.Kill(entireProcessTree: true); }
        catch (Exception e) when (e is InvalidOperationException or Win32Exception) { logger.LogDebug(e, "Processo de login já encerrado"); }
    }

    private static AiLoginStatus ToStatus(Session s)
    {
        lock (s.Gate) return new(s.Id, s.Provider, s.State, s.Url, s.DeviceCode, s.NeedsCode && s.State == AiLoginState.WaitingBrowser, s.Message);
    }

    private void Sweep()
    {
        foreach (var s in _sessions.Values.Where(s => s.FinishedAt is { } f && DateTime.UtcNow - f > TimeSpan.FromMinutes(10)))
            _sessions.TryRemove(s.Id, out _);
    }

    public void Dispose()
    {
        foreach (var s in _sessions.Values) Finish(s, AiLoginState.Cancelled, "Servidor encerrado.");
    }
}
