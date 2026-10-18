namespace Kronyx.Application.Ai.Repository;

/// <summary>Regras sobre caminhos: o que é código, teste, configuração, o que deve ser ignorado e o que nunca pode ser lido.</summary>
public static class RepositoryFiles
{
    private static readonly string[] IgnoredDirs =
        ["node_modules", "vendor", "dist", "build", "bin", "obj", "target", "packages", "__pycache__", ".venv", "venv", "coverage", ".next", ".nuxt", ".idea", ".vs", ".git", "out", "Pods", ".gradle", "bower_components"];

    private static readonly HashSet<string> BinaryExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".png", ".jpg", ".jpeg", ".gif", ".webp", ".ico", ".svg", ".bmp", ".pdf", ".zip", ".gz", ".tar", ".7z", ".rar", ".jar", ".war", ".dll", ".exe", ".so", ".dylib", ".pdb",
        ".woff", ".woff2", ".ttf", ".eot", ".otf", ".mp3", ".mp4", ".mov", ".avi", ".psd", ".class", ".pyc", ".bin", ".dat", ".db", ".sqlite", ".mdb", ".xls", ".xlsx", ".doc", ".docx", ".ppt", ".pptx", ".map",
    };

    private static readonly string[] LockFiles = ["package-lock.json", "yarn.lock", "pnpm-lock.yaml", "composer.lock", "Gemfile.lock", "poetry.lock", "Cargo.lock", "packages.lock.json", "go.sum", "Pipfile.lock"];

    /// <summary>Linguagem pelo tipo de arquivo; só o que é código-fonte (para estatísticas e amostragem).</summary>
    private static readonly Dictionary<string, string> SourceLanguages = new(StringComparer.OrdinalIgnoreCase)
    {
        [".cs"] = "C#", [".razor"] = "C#", [".cshtml"] = "C#", [".ts"] = "TypeScript", [".tsx"] = "TypeScript", [".js"] = "JavaScript", [".jsx"] = "JavaScript", [".mjs"] = "JavaScript",
        [".vue"] = "Vue", [".py"] = "Python", [".java"] = "Java", [".kt"] = "Kotlin", [".go"] = "Go", [".rs"] = "Rust", [".rb"] = "Ruby", [".php"] = "PHP", [".swift"] = "Swift",
        [".sql"] = "SQL", [".c"] = "C", [".h"] = "C", [".cpp"] = "C++", [".hpp"] = "C++", [".scala"] = "Scala", [".dart"] = "Dart", [".sh"] = "Shell", [".ps1"] = "PowerShell",
        [".cbl"] = "COBOL", [".cob"] = "COBOL", [".pas"] = "Pascal", [".vb"] = "Visual Basic", [".groovy"] = "Groovy", [".lua"] = "Lua", [".r"] = "R",
    };

    public static string Normalize(string path) => path.Replace('\\', '/').TrimStart('/');

    public static bool IsIgnored(string path)
    {
        var p = Normalize(path);
        var segments = p.Split('/');
        if (segments[..^1].Any(s => IgnoredDirs.Contains(s, StringComparer.OrdinalIgnoreCase))) return true;
        var name = segments[^1];
        if (LockFiles.Contains(name, StringComparer.OrdinalIgnoreCase)) return true;
        if (name.EndsWith(".min.js", StringComparison.OrdinalIgnoreCase) || name.EndsWith(".min.css", StringComparison.OrdinalIgnoreCase)) return true;
        if (name.EndsWith(".g.cs", StringComparison.OrdinalIgnoreCase) || name.EndsWith(".designer.cs", StringComparison.OrdinalIgnoreCase)) return true;
        return BinaryExtensions.Contains(Path.GetExtension(name));
    }

    /// <summary>Arquivos que podem guardar credenciais: nunca são lidos nem enviados à IA.</summary>
    public static bool IsSensitive(string path)
    {
        var name = Normalize(path).Split('/')[^1].ToLowerInvariant();
        if (name == ".env" || name.StartsWith(".env.") && !name.EndsWith(".example") && !name.EndsWith(".sample") && !name.EndsWith(".template")) return true;
        if (name.EndsWith(".pem") || name.EndsWith(".key") || name.EndsWith(".pfx") || name.EndsWith(".p12") || name.EndsWith(".jks") || name.EndsWith(".keystore") || name.EndsWith(".ppk")) return true;
        if (name.StartsWith("id_rsa") || name.StartsWith("id_dsa") || name.StartsWith("id_ecdsa") || name.StartsWith("id_ed25519")) return true;
        return name is "credentials" or "credentials.json" or "secrets.json" or "secrets.yml" or "secrets.yaml" or ".npmrc" or ".pypirc" or ".netrc" or "service-account.json" || name.StartsWith("secrets.");
    }

    public static string? LanguageOf(string path) => SourceLanguages.GetValueOrDefault(Path.GetExtension(Normalize(path)));

    /// <summary>Código gerado ou de dados (migrations, traduções, definições de tipos): ocupa espaço sem dizer nada sobre a qualidade do projeto.</summary>
    public static bool IsLowValue(string path)
    {
        var p = "/" + Normalize(path).ToLowerInvariant();
        var name = p[(p.LastIndexOf('/') + 1)..];
        return p.Contains("/migrations/") || name.EndsWith("modelsnapshot.cs") || p.Contains("/i18n/") || p.Contains("/locales/") || p.Contains("/locale/") || p.Contains("/translations/")
            || name.StartsWith("translations.") || name.EndsWith(".d.ts") || name.EndsWith(".generated.cs") || name.EndsWith(".generated.ts") || name == "reference.cs" || name.EndsWith(".pb.go") || name.EndsWith("_pb2.py");
    }

    public static bool IsSource(string path) => LanguageOf(path) is not null && !IsIgnored(path);

    public static bool IsTest(string path)
    {
        var p = "/" + Normalize(path).ToLowerInvariant();
        var name = p[(p.LastIndexOf('/') + 1)..];
        return p.Contains("/test/") || p.Contains("/tests/") || p.Contains("/__tests__/") || p.Contains("/spec/") || p.Contains("/e2e/") || p.Contains(".tests/") || p.Contains(".test/")
            || name.Contains(".test.") || name.Contains(".spec.") || name.Contains("_test.") || name.Contains("_spec.") || name.StartsWith("test_") || name.EndsWith("tests.cs") || name.EndsWith("test.cs") || name.EndsWith("test.java");
    }

    public static bool IsCiConfig(string path)
    {
        var p = Normalize(path).ToLowerInvariant();
        return p.StartsWith(".github/workflows/") && (p.EndsWith(".yml") || p.EndsWith(".yaml")) || p is ".gitlab-ci.yml" or "azure-pipelines.yml" or "jenkinsfile" or "bitbucket-pipelines.yml" or ".travis.yml" or ".circleci/config.yml" or "cloudbuild.yaml";
    }

    public static bool IsManifest(string path)
    {
        var name = Normalize(path).Split('/')[^1].ToLowerInvariant();
        return name is "package.json" or "pom.xml" or "build.gradle" or "build.gradle.kts" or "requirements.txt" or "pyproject.toml" or "go.mod" or "cargo.toml" or "composer.json" or "gemfile" or "pipfile"
            or "directory.packages.props" or "directory.build.props" or "global.json" or "tsconfig.json" or "vite.config.ts" or "angular.json" || name.EndsWith(".csproj");
    }

    public static bool IsContainerFile(string path)
    {
        var name = Normalize(path).Split('/')[^1].ToLowerInvariant();
        return name == "dockerfile" || name.StartsWith("dockerfile.") || name.StartsWith("docker-compose") || name == "compose.yaml" || name == "compose.yml";
    }

    public static bool IsReadme(string path)
    {
        var p = Normalize(path);
        return !p.Contains('/') && p.StartsWith("readme", StringComparison.OrdinalIgnoreCase);
    }

    public static bool IsLicense(string path) => !Normalize(path).Contains('/') && Normalize(path).StartsWith("licen", StringComparison.OrdinalIgnoreCase);
}
