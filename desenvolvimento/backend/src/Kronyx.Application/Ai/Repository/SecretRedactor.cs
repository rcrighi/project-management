using System.Text.RegularExpressions;

namespace Kronyx.Application.Ai.Repository;

/// <summary>Possível segredo encontrado no código; o valor nunca é guardado.</summary>
public record SecretHit(string Path, int Line, string Kind);

/// <summary>
/// Oculta credenciais antes de o código ir para o modelo de IA e registra onde elas estavam (sem o valor).
/// É uma defesa por padrões: reduz o risco, mas não garante que nenhum segredo escape.
/// </summary>
public static class SecretRedactor
{
    public const string Mask = "«OCULTO»";

    private static readonly (string Kind, Regex Pattern)[] Whole =
    [
        ("Chave privada", new(@"-----BEGIN [A-Z ]*PRIVATE KEY-----[\s\S]*?(-----END [A-Z ]*PRIVATE KEY-----|$)", RegexOptions.Compiled)),
        ("Chave de acesso AWS", new(@"\b(AKIA|ASIA)[0-9A-Z]{16}\b", RegexOptions.Compiled)),
        ("Token do GitHub", new(@"\b(gh[pousr]_[A-Za-z0-9]{30,}|github_pat_[A-Za-z0-9_]{40,})\b", RegexOptions.Compiled)),
        ("Token do Slack", new(@"\bxox[abprs]-[A-Za-z0-9-]{10,}\b", RegexOptions.Compiled)),
        ("Chave de API (sk-)", new(@"\bsk-[A-Za-z0-9_-]{20,}\b", RegexOptions.Compiled)),
        ("Chave de API do Google", new(@"\bAIza[0-9A-Za-z_-]{35}\b", RegexOptions.Compiled)),
        ("JWT", new(@"\beyJ[A-Za-z0-9_-]{8,}\.eyJ[A-Za-z0-9_-]{8,}\.[A-Za-z0-9_-]{8,}\b", RegexOptions.Compiled)),
    ];

    // atribuições como password = "valor", "apiKey": "valor", Password=valor; (cadeias de conexão)
    private static readonly Regex Assignment = new(
        @"(?<key>(?:password|passwd|pwd|secret|client_?secret|api[_-]?key|access[_-]?key|private[_-]?key|auth[_-]?token|token|connection_?string)\w*)(?<sep>[""']?\s*[:=]\s*)(?<quote>[""'])(?<value>[^""'\r\n]{6,})\k<quote>",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);
    private static readonly Regex ConnectionPassword = new(@"(?<key>\b(?:Password|Pwd)\s*=\s*)(?<value>[^;""'\r\n]{4,})", RegexOptions.IgnoreCase | RegexOptions.Compiled);

    // valores que claramente são exemplos ou referências a variáveis, não segredos
    private static readonly Regex Placeholder = new(@"^(\$\{.*\}|\{\{.*\}\}|%.*%|<.*>|\*+|x{4,}|your[_-].*|change[_-]?me|example.*|placeholder.*|process\.env.*|env\(.*|os\.environ.*|getenv.*|null|none|true|false|\.\.\.)$", RegexOptions.IgnoreCase | RegexOptions.Compiled);

    public static string Redact(string path, string content, List<SecretHit> hits)
    {
        var text = content;
        foreach (var (kind, pattern) in Whole)
            text = pattern.Replace(text, m => { Add(hits, path, text, m.Index, kind); return Mask; });

        text = Assignment.Replace(text, m =>
        {
            var value = m.Groups["value"].Value;
            if (Placeholder.IsMatch(value.Trim())) return m.Value;
            Add(hits, path, text, m.Index, "Credencial em atribuição");
            return $"{m.Groups["key"].Value}{m.Groups["sep"].Value}{m.Groups["quote"].Value}{Mask}{m.Groups["quote"].Value}";
        });
        text = ConnectionPassword.Replace(text, m =>
        {
            if (Placeholder.IsMatch(m.Groups["value"].Value.Trim())) return m.Value;
            Add(hits, path, text, m.Index, "Senha em cadeia de conexão");
            return $"{m.Groups["key"].Value}{Mask}";
        });
        return text;
    }

    private static void Add(List<SecretHit> hits, string path, string text, int index, string kind)
    {
        var line = 1 + text.AsSpan(0, Math.Min(index, text.Length)).Count('\n');
        if (!hits.Any(h => h.Path == path && h.Line == line && h.Kind == kind)) hits.Add(new(path, line, kind));
    }
}
