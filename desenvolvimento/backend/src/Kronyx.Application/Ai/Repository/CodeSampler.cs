namespace Kronyx.Application.Ai.Repository;

/// <summary>O que cada análise precisa ler do código.</summary>
public enum SampleFocus { None, General, Security, Architecture, Tests }

/// <summary>Escolhe, dentro de um orçamento, os arquivos que melhor representam o repositório.</summary>
public static class CodeSampler
{
    private const long UnknownSize = 6_000;
    private const long TooBig = 120_000;
    private static readonly string[] SecurityHints = ["auth", "login", "token", "password", "secret", "security", "crypt", "jwt", "oauth", "session", "cors", "upload", "sql", "query", "controller", "middleware", "permission", "config", "startup", "program"];
    private static readonly string[] EntryHints = ["program", "startup", "main", "app", "index", "server", "router", "routes", "container", "dependencyinjection", "module", "application"];

    public static IReadOnlyList<RepoFile> Select(IReadOnlyList<RepoFile> files, SampleFocus focus, int max)
    {
        if (focus == SampleFocus.None || max <= 0) return [];
        var eligible = files
            .Where(f => RepositoryFiles.IsSource(f.Path) && !RepositoryFiles.IsSensitive(f.Path) && (f.Size ?? UnknownSize) is > 0 and <= TooBig)
            .Where(f => focus == SampleFocus.Tests ? RepositoryFiles.IsTest(f.Path) : !RepositoryFiles.IsTest(f.Path))
            .Where(f => !RepositoryFiles.IsLowValue(f.Path))
            .ToList();
        eligible = DropDuplicates(eligible);
        if (eligible.Count == 0) return [];

        // Um grupo por pasta de módulo (2 primeiros níveis): a amostra percorre os grupos em rodízio para cobrir o repositório todo.
        var groups = eligible
            .GroupBy(f => GroupOf(f.Path))
            .Select(g => g.OrderByDescending(f => Score(f, focus)).ThenBy(f => f.Path, StringComparer.Ordinal).ToList())
            .OrderByDescending(g => g.Sum(f => f.Size ?? UnknownSize))
            .ThenBy(g => g[0].Path, StringComparer.Ordinal)
            .ToList();

        var picked = new List<RepoFile>();
        for (var round = 0; picked.Count < max; round++)
        {
            var any = false;
            foreach (var g in groups)
            {
                if (round >= g.Count) continue;
                any = true;
                picked.Add(g[round]);
                if (picked.Count >= max) break;
            }
            if (!any) break;
        }
        return picked;
    }

    /// <summary>Projetos com várias cópias do mesmo componente (mesmo nome e tamanho em pastas diferentes) gastariam a amostra relendo o mesmo arquivo.</summary>
    private static List<RepoFile> DropDuplicates(List<RepoFile> files)
    {
        var seen = new HashSet<(string Name, long Size)>();
        var result = new List<RepoFile>();
        foreach (var f in files.OrderBy(f => f.Path, StringComparer.Ordinal))
        {
            if (f.Size is { } size && !seen.Add((RepositoryFiles.Normalize(f.Path).Split('/')[^1], size))) continue;
            result.Add(f);
        }
        return result;
    }

    private static string GroupOf(string path)
    {
        var parts = RepositoryFiles.Normalize(path).Split('/');
        return string.Join('/', parts.Take(Math.Min(2, parts.Length - 1)));
    }

    /// <summary>Prefere arquivos de tamanho médio (os muito pequenos dizem pouco), mais próximos da raiz e, conforme o foco, os de nomes relevantes.</summary>
    private static double Score(RepoFile f, SampleFocus focus)
    {
        var size = f.Size ?? UnknownSize;
        var score = Math.Min(size, 25_000) / 1000.0;
        var name = RepositoryFiles.Normalize(f.Path).ToLowerInvariant();
        score -= name.Count(c => c == '/') * 0.6;
        var hints = focus == SampleFocus.Security ? SecurityHints : focus == SampleFocus.Architecture ? EntryHints : [];
        if (hints.Any(name.Contains)) score += 12;
        return score;
    }

    /// <summary>Arquivos de contexto lidos sempre: README, manifestos, contêineres e pipelines.</summary>
    public static IReadOnlyList<RepoFile> KeyFiles(IReadOnlyList<RepoFile> files, int max)
    {
        int Rank(string p) => RepositoryFiles.IsReadme(p) ? 0 : RepositoryFiles.IsManifest(p) ? 1 : RepositoryFiles.IsContainerFile(p) ? 2 : RepositoryFiles.IsCiConfig(p) ? 3 : 9;
        return files
            .Where(f => !RepositoryFiles.IsSensitive(f.Path) && !RepositoryFiles.IsIgnored(f.Path))
            .Where(f => Rank(f.Path) < 9 && (f.Size ?? 0) <= 200_000)
            .OrderBy(f => Rank(f.Path)).ThenBy(f => RepositoryFiles.Normalize(f.Path).Count(c => c == '/')).ThenBy(f => f.Path, StringComparer.Ordinal)
            .Take(max).ToList();
    }
}
