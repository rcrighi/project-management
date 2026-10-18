using System.ComponentModel;
using System.Diagnostics;
using System.Text.Json;
using Kronyx.Domain.Ai;
using Microsoft.Extensions.Configuration;

namespace Kronyx.Infrastructure.Ai;

/// <summary>Execução dos CLIs oficiais de IA (Claude Code, Codex, Gemini CLI) no servidor da API.</summary>
public class AiCliTools(IConfiguration config)
{
    /// <summary>Comando e argumentos de uma pergunta mínima em cada CLI. O comando vem só da configuração do servidor, nunca do usuário.</summary>
    public (string Command, string[] Version, string[] Ask)? CliFor(AiProvider p)
    {
        const string ping = "Responda apenas com a palavra: ok";
        return p switch
        {
            AiProvider.Anthropic => (config["Ai:Cli:Claude"] ?? "claude", ["--version"], ["-p", ping]),
            AiProvider.OpenAI => (config["Ai:Cli:Codex"] ?? "codex", ["--version"], ["exec", ping]),
            AiProvider.Gemini => (config["Ai:Cli:Gemini"] ?? "gemini", ["--version"], ["-p", ping]),
            _ => null,
        };
    }


    public string CommandFor(AiProvider p) => CliFor(p)!.Value.Command;

    /// <summary>Pasta pessoal do usuário da API, onde cada CLI guarda o login (volume persistente no Docker).</summary>
    public static string Home => Environment.GetEnvironmentVariable("HOME") is { Length: > 0 } h ? h : Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);

    public static string GeminiCredentials => Path.Combine(Home, ".gemini", "oauth_creds.json");

    /// <summary>Diz se o CLI está logado numa conta (e, quando o CLI informa, qual).</summary>
    public async Task<(bool LoggedIn, string? Account)> LoginStateAsync(AiProvider provider, CancellationToken ct)
    {
        try
        {
            switch (provider)
            {
                case AiProvider.Anthropic:
                    var c = await RunAsync(CommandFor(provider), ["auth", "status"], TimeSpan.FromSeconds(15), ct);
                    if (c.ExitCode != 0 && string.IsNullOrWhiteSpace(c.Output)) return (false, null);
                    using (var doc = JsonDocument.Parse(c.Output))
                    {
                        var ok = doc.RootElement.TryGetProperty("loggedIn", out var l) && l.ValueKind == JsonValueKind.True;
                        var who = doc.RootElement.TryGetProperty("email", out var e) ? e.GetString() : null;
                        return (ok, ok ? who : null);
                    }
                case AiProvider.OpenAI:
                    var x = await RunAsync(CommandFor(provider), ["login", "status"], TimeSpan.FromSeconds(15), ct);
                    var text = x.Output + " " + x.Error;
                    return (x.ExitCode == 0 && text.Contains("Logged in", StringComparison.OrdinalIgnoreCase), null);
                case AiProvider.Gemini:
                    return (File.Exists(GeminiCredentials), null);
            }
        }
        catch (Exception e) when (e is Win32Exception or TimeoutException or JsonException) { }
        return (false, null);
    }

    public async Task LogoutAsync(AiProvider provider, CancellationToken ct)
    {
        switch (provider)
        {
            case AiProvider.Anthropic: await RunAsync(CommandFor(provider), ["auth", "logout"], TimeSpan.FromSeconds(20), ct); break;
            case AiProvider.OpenAI: await RunAsync(CommandFor(provider), ["logout"], TimeSpan.FromSeconds(20), ct); break;
            case AiProvider.Gemini:
                foreach (var f in new[] { "oauth_creds.json", "google_accounts.json" })
                    if (Path.Combine(Home, ".gemini", f) is var path && File.Exists(path)) File.Delete(path);
                break;
        }
    }

    public static string FirstLine(string? text)
    {
        var line = (text ?? string.Empty).Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).FirstOrDefault() ?? "sem detalhes";
        return line.Length > 200 ? line[..200] + "…" : line;
    }

    /// <summary>Executa o CLI enviando o texto pela entrada padrão, numa pasta vazia (para que ele não enxergue arquivos do servidor).</summary>
    public static async Task<(int ExitCode, string Output, string? Error)> RunWithInputAsync(string command, string[] args, string stdin, TimeSpan timeout, CancellationToken ct)
    {
        var workDir = Directory.CreateTempSubdirectory("kronyx-ai-").FullName;
        try
        {
            var info = new ProcessStartInfo(command) { RedirectStandardOutput = true, RedirectStandardError = true, RedirectStandardInput = true, UseShellExecute = false, CreateNoWindow = true, WorkingDirectory = workDir };
            foreach (var a in args) info.ArgumentList.Add(a);
            using var process = Process.Start(info) ?? throw new Win32Exception("Não foi possível iniciar o processo.");
            using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            cts.CancelAfter(timeout);
            var stdout = process.StandardOutput.ReadToEndAsync(cts.Token);
            var stderr = process.StandardError.ReadToEndAsync(cts.Token);
            try
            {
                await process.StandardInput.WriteAsync(stdin.AsMemory(), cts.Token);
                process.StandardInput.Close();
                await process.WaitForExitAsync(cts.Token);
                return (process.ExitCode, (await stdout).Trim(), (await stderr).Trim() is { Length: > 0 } e ? e : null);
            }
            catch (OperationCanceledException) when (!ct.IsCancellationRequested)
            {
                try { process.Kill(entireProcessTree: true); } catch (InvalidOperationException) { }
                throw new TimeoutException();
            }
        }
        finally
        {
            try { Directory.Delete(workDir, recursive: true); } catch (IOException) { }
        }
    }

    public static async Task<(int ExitCode, string Output, string? Error)> RunAsync(string command, string[] args, TimeSpan timeout, CancellationToken ct)
    {
        var info = new ProcessStartInfo(command) { RedirectStandardOutput = true, RedirectStandardError = true, RedirectStandardInput = true, UseShellExecute = false, CreateNoWindow = true };
        foreach (var a in args) info.ArgumentList.Add(a); // sem shell: argumentos não são interpretados
        using var process = Process.Start(info) ?? throw new Win32Exception("Não foi possível iniciar o processo.");
        process.StandardInput.Close(); // o CLI não pode ficar esperando entrada
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        cts.CancelAfter(timeout);
        var stdout = process.StandardOutput.ReadToEndAsync(cts.Token);
        var stderr = process.StandardError.ReadToEndAsync(cts.Token);
        try
        {
            await process.WaitForExitAsync(cts.Token);
            return (process.ExitCode, (await stdout).Trim(), (await stderr).Trim() is { Length: > 0 } e ? e : null);
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            try { process.Kill(entireProcessTree: true); } catch (InvalidOperationException) { }
            throw new TimeoutException();
        }
    }

}
