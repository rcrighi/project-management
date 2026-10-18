using System.Text.RegularExpressions;

namespace Kronyx.Application.Mentions;

/// <summary>Encontra as menções (@login) de um texto.</summary>
public static partial class MentionParser
{
    // O "@" só vale no início de uma palavra (não casa com e-mails como fulano@empresa.com).
    [GeneratedRegex(@"(?<![\w@.\-])@([\w.\-]+)", RegexOptions.CultureInvariant)]
    private static partial Regex Token();

    /// <summary>Logins mencionados que existem em <paramref name="knownLogins"/> (sem repetição, em minúsculas, na ordem do texto).</summary>
    public static IReadOnlyList<string> Resolve(string? text, IReadOnlySet<string> knownLogins)
    {
        var found = new List<string>();
        if (string.IsNullOrEmpty(text)) return found;
        foreach (Match m in Token().Matches(text))
        {
            // "@ana." no fim de frase: a pontuação final não faz parte do login.
            var candidate = m.Groups[1].Value.ToLowerInvariant();
            while (candidate.Length > 0 && !knownLogins.Contains(candidate)) candidate = candidate[..^1].TrimEnd('.', '-', '_');
            if (candidate.Length > 0 && !found.Contains(candidate)) found.Add(candidate);
        }
        return found;
    }
}
