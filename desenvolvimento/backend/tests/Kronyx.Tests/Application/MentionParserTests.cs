using Kronyx.Application.Mentions;

namespace Kronyx.Tests.Application;

public class MentionParserTests
{
    private static readonly IReadOnlySet<string> Known = new HashSet<string>(["ana", "joao.silva", "admin"], StringComparer.OrdinalIgnoreCase);

    [Theory]
    [InlineData("Oi @ana, veja isso", "ana")]
    [InlineData("Fala @Ana.", "ana")]
    [InlineData("@joao.silva decide?", "joao.silva")]
    [InlineData("(@admin)", "admin")]
    [InlineData("@ana@ana @ana", "ana")]
    public void Resolve_FindsKnownLogins(string text, string expected)
        => Assert.Equal([expected], MentionParser.Resolve(text, Known));

    [Theory]
    [InlineData("sem menção")]
    [InlineData("@desconhecido")]
    [InlineData("ana@empresa.com")]
    [InlineData("")]
    public void Resolve_IgnoresUnknownAndEmails(string text) => Assert.Empty(MentionParser.Resolve(text, Known));

    [Fact]
    public void Resolve_KeepsTextOrder() => Assert.Equal(["admin", "ana"], MentionParser.Resolve("@admin e @ana", Known));
}
