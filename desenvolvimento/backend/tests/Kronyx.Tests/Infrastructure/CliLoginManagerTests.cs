using Kronyx.Application.Ai;
using Kronyx.Domain.Ai;
using Kronyx.Infrastructure.Ai;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;

namespace Kronyx.Tests.Infrastructure;

/// <summary>Testa o protocolo de login com CLIs de mentira (scripts que imitam a saída do Claude Code e do Codex).</summary>
public class CliLoginManagerTests : IDisposable
{
    private readonly string _dir = Directory.CreateTempSubdirectory("kronyx-cli").FullName;

    public void Dispose() => Directory.Delete(_dir, recursive: true);

    private string Script(string name, string body)
    {
        var path = Path.Combine(_dir, name);
        File.WriteAllText(path, "#!/bin/bash\n" + body);
        File.SetUnixFileMode(path, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        return path;
    }

    private static CliLoginManager Manager(string claude, string codex)
    {
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?> { ["Ai:Cli:Claude"] = claude, ["Ai:Cli:Codex"] = codex }).Build();
        return new CliLoginManager(new AiCliTools(config), NullLogger<CliLoginManager>.Instance);
    }

    private static async Task<AiLoginStatus> WaitAsync(CliLoginManager m, Guid id, Func<AiLoginStatus, bool> until)
    {
        for (var i = 0; i < 100; i++)
        {
            var s = m.Get(id)!;
            if (until(s)) return s;
            await Task.Delay(100);
        }
        throw new TimeoutException("O estado esperado não foi alcançado: " + m.Get(id));
    }

    [Fact]
    public async Task Claude_ShowsLink_ThenAcceptsPastedCode_AndCompletes()
    {
        var claude = Script("claude", "echo 'Opening browser to sign in…'\necho \"If the browser didn't open, visit: https://claude.com/cai/oauth/authorize?code=true&state=xyz\"\nread -p 'Paste code here if prompted > ' code\n[ \"$code\" = \"abc123#xyz\" ] && exit 0\necho 'invalid code' >&2\nexit 1\n");
        using var m = Manager(claude, "codex-inexistente");

        var started = m.Start(AiProvider.Anthropic);
        var waiting = await WaitAsync(m, started.Id, s => s.State == AiLoginState.WaitingBrowser);
        Assert.Equal("https://claude.com/cai/oauth/authorize?code=true&state=xyz", waiting.Url);
        Assert.True(waiting.NeedsCode);

        await m.SubmitCodeAsync(started.Id, "abc123\n");
        var done = await WaitAsync(m, started.Id, s => s.State is AiLoginState.Completed or AiLoginState.Failed);
        Assert.Equal(AiLoginState.Completed, done.State);
    }

    [Fact]
    public async Task Claude_WrongCode_Fails()
    {
        var claude = Script("claude", "echo 'visit: https://claude.com/x'\nread code\necho 'bad' >&2\nexit 1\n");
        using var m = Manager(claude, "x");
        var id = m.Start(AiProvider.Anthropic).Id;
        await WaitAsync(m, id, s => s.NeedsCode);
        await m.SubmitCodeAsync(id, "errado");
        var done = await WaitAsync(m, id, s => s.State == AiLoginState.Failed);
        Assert.Contains("bad", done.Message);
    }

    [Fact]
    public async Task Codex_ShowsDeviceCode_AndCompletesWithoutPastedCode()
    {
        var codex = Script("codex", "echo 'Open this link'\necho '   https://auth.openai.com/codex/device'\necho 'Enter this one-time code (expires in 15 minutes)'\necho '   20UR-YFZP6'\nsleep 1\nexit 0\n");
        using var m = Manager("x", codex);
        var id = m.Start(AiProvider.OpenAI).Id;
        var waiting = await WaitAsync(m, id, s => s.State == AiLoginState.WaitingBrowser);
        Assert.Equal("https://auth.openai.com/codex/device", waiting.Url);
        Assert.Equal("20UR-YFZP6", waiting.DeviceCode);
        Assert.False(waiting.NeedsCode);
        Assert.Equal(AiLoginState.Completed, (await WaitAsync(m, id, s => s.State == AiLoginState.Completed)).State);
    }

    [Fact]
    public async Task MissingCli_FailsWithAClearMessage_AndCancelStopsTheProcess()
    {
        using var m = Manager(Path.Combine(_dir, "nao-existe"), "x");
        var failed = m.Start(AiProvider.Anthropic);
        Assert.Equal(AiLoginState.Failed, failed.State);
        Assert.Contains("não encontrado", failed.Message);

        var claude = Script("claude2", "echo 'visit: https://claude.com/y'\nsleep 60\n");
        using var m2 = Manager(claude, "x");
        var id = m2.Start(AiProvider.Anthropic).Id;
        await WaitAsync(m2, id, s => s.Url is not null);
        m2.Cancel(id);
        Assert.Equal(AiLoginState.Cancelled, m2.Get(id)!.State);
    }

    [Fact]
    public void Providers_WithoutCli_AreRejected()
        => Assert.Throws<Kronyx.Domain.Common.DomainException>(() => Manager("x", "y").Start(AiProvider.Mistral));

    private const string ClaudeFake = "echo 'visit: https://claude.com/cai/oauth/authorize?code=true&state=ST4TE'\nread -p '> ' code\n[ \"$code\" = \"abc#ST4TE\" ] && exit 0\necho \"Login failed: got [$code]\" >&2\nexit 1\n";

    [Theory]
    [InlineData("abc")]            // duplo clique: só a primeira parte do "código#estado"
    [InlineData("abc#")]
    [InlineData("  abc#ST4TE  ")]  // código completo, com espaços ao redor
    public async Task Claude_CompletesTheStateAutomatically(string pasted)
    {
        using var m = Manager(Script("claude", ClaudeFake), "x");
        var id = m.Start(AiProvider.Anthropic).Id;
        await WaitAsync(m, id, s => s.NeedsCode);
        await m.SubmitCodeAsync(id, pasted);
        Assert.Equal(AiLoginState.Completed, (await WaitAsync(m, id, s => s.State is AiLoginState.Completed or AiLoginState.Failed)).State);
    }

    [Fact]
    public async Task Claude_RejectsACodeFromAnotherAttempt_WithoutSpendingIt()
    {
        using var m = Manager(Script("claude", ClaudeFake), "x");
        var id = m.Start(AiProvider.Anthropic).Id;
        await WaitAsync(m, id, s => s.NeedsCode);
        var ex = await Assert.ThrowsAsync<Kronyx.Domain.Common.DomainException>(() => m.SubmitCodeAsync(id, "abc#OUTRO"));
        Assert.Contains("outra tentativa", ex.Message);
        Assert.True(m.Get(id)!.NeedsCode); // continua aguardando o código certo
    }

    [Fact]
    public async Task Claude_Http400_GetsAnExplanation()
    {
        var claude = Script("claude", "echo 'visit: https://claude.com/x?state=S'\nread code\necho 'Login failed: Request failed with status code 400' >&2\nexit 1\n");
        using var m = Manager(claude, "x");
        var id = m.Start(AiProvider.Anthropic).Id;
        await WaitAsync(m, id, s => s.NeedsCode);
        await m.SubmitCodeAsync(id, "qualquer");
        var failed = await WaitAsync(m, id, s => s.State == AiLoginState.Failed);
        Assert.Contains("Tentar novamente", failed.Message);
    }
}
