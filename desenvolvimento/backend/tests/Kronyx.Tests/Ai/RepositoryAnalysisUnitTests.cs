using Kronyx.Application.Ai.Repository;

namespace Kronyx.Tests.Ai;

public class RepositoryFilesTests
{
    [Theory]
    [InlineData("node_modules/lodash/index.js", true)]
    [InlineData("src/bin/Debug/app.dll", true)]
    [InlineData("package-lock.json", true)]
    [InlineData("wwwroot/app.min.js", true)]
    [InlineData("assets/logo.png", true)]
    [InlineData("src/Orders/OrderService.cs", false)]
    [InlineData("README.md", false)]
    public void IsIgnored(string path, bool expected) => Assert.Equal(expected, RepositoryFiles.IsIgnored(path));

    [Theory]
    [InlineData(".env", true)]
    [InlineData("config/.env.production", true)]
    [InlineData(".env.example", false)]
    [InlineData("deploy/server.pem", true)]
    [InlineData("keys/id_rsa", true)]
    [InlineData("secrets.json", true)]
    [InlineData("src/Program.cs", false)]
    public void IsSensitive(string path, bool expected) => Assert.Equal(expected, RepositoryFiles.IsSensitive(path));

    [Theory]
    [InlineData("tests/Kronyx.Tests/UserTests.cs", true)]
    [InlineData("src/app/user.spec.ts", true)]
    [InlineData("pkg/user_test.go", true)]
    [InlineData("src/app/user.ts", false)]
    [InlineData("src/Latest/Service.cs", false)]
    public void IsTest(string path, bool expected) => Assert.Equal(expected, RepositoryFiles.IsTest(path));

    [Fact]
    public void Classifies_KeyFiles()
    {
        Assert.True(RepositoryFiles.IsReadme("README.md"));
        Assert.False(RepositoryFiles.IsReadme("docs/README.md"));
        Assert.True(RepositoryFiles.IsCiConfig(".github/workflows/build.yml"));
        Assert.True(RepositoryFiles.IsCiConfig(".gitlab-ci.yml"));
        Assert.True(RepositoryFiles.IsManifest("src/Api/Api.csproj"));
        Assert.True(RepositoryFiles.IsManifest("frontend/package.json"));
        Assert.True(RepositoryFiles.IsContainerFile("backend/Dockerfile"));
        Assert.Equal("C#", RepositoryFiles.LanguageOf("a/B.cs"));
        Assert.Null(RepositoryFiles.LanguageOf("a/B.md"));
    }
}

public class SecretRedactorTests
{
    [Fact]
    public void Redacts_KnownTokens_AndRecordsWhereWithoutTheValue()
    {
        var hits = new List<SecretHit>();
        var code = "var a = 1;\nvar aws = \"AKIAIOSFODNN7EXAMPLE\";\nvar gh = \"ghp_abcdefghijklmnopqrstuvwxyz0123456789\";\n";
        var result = SecretRedactor.Redact("src/Config.cs", code, hits);
        Assert.DoesNotContain("AKIAIOSFODNN7EXAMPLE", result);
        Assert.DoesNotContain("ghp_abcdef", result);
        Assert.Contains(SecretRedactor.Mask, result);
        Assert.Contains(hits, h => h.Path == "src/Config.cs" && h.Line == 2 && h.Kind.Contains("AWS"));
        Assert.Contains(hits, h => h.Line == 3 && h.Kind.Contains("GitHub"));
        Assert.DoesNotContain(hits, h => h.Kind.Contains("EXAMPLE"));
    }

    [Fact]
    public void Redacts_AssignedPasswords_KeepingTheNameOfTheField()
    {
        var hits = new List<SecretHit>();
        var result = SecretRedactor.Redact("a.json", "{ \"password\": \"s3cr3t-value!\",\n \"apiKey\": \"abc12345xyz\",\n \"name\": \"ok\" }", hits);
        Assert.DoesNotContain("s3cr3t-value", result);
        Assert.DoesNotContain("abc12345xyz", result);
        Assert.Contains("\"password\": \"" + SecretRedactor.Mask + "\"", result);
        Assert.Contains("\"name\": \"ok\"", result);
        Assert.Equal(2, hits.Count);
    }

    [Fact]
    public void Redacts_ConnectionStringPasswords_AndPrivateKeys()
    {
        var hits = new List<SecretHit>();
        var result = SecretRedactor.Redact("appsettings.json", "Host=db;Username=app;Password=Sup3rSecret;Database=x\n-----BEGIN RSA PRIVATE KEY-----\nMIIEabc\n-----END RSA PRIVATE KEY-----", hits);
        Assert.DoesNotContain("Sup3rSecret", result);
        Assert.DoesNotContain("MIIEabc", result);
        Assert.Contains("Host=db;Username=app;Password=" + SecretRedactor.Mask, result);
        Assert.Equal(2, hits.Count);
    }

    [Theory]
    [InlineData("password = \"${DB_PASSWORD}\"")]
    [InlineData("token: \"process.env.TOKEN\"")]
    [InlineData("secret = \"changeme\"")]
    [InlineData("var token = GetToken();")]
    public void LeavesPlaceholdersAndVariablesAlone(string line)
    {
        var hits = new List<SecretHit>();
        Assert.Equal(line, SecretRedactor.Redact("a.cs", line, hits));
        Assert.Empty(hits);
    }
}

public class CodeSamplerTests
{
    private static RepoFile F(string path, long size = 5000) => new(path, size);

    private static readonly RepoFile[] Repo =
    [
        F("README.md"), F("src/Api/Program.cs", 3000), F("src/Api/Controllers/AuthController.cs", 9000), F("src/Api/Controllers/OrdersController.cs", 7000),
        F("src/Domain/Order.cs", 4000), F("src/Domain/Customer.cs", 2000), F("src/Infra/Db.cs", 8000), F("web/src/app.ts", 6000), F("web/src/utils.ts", 500),
        F("tests/Api/OrdersTests.cs", 4000), F("node_modules/x/index.js", 90000), F(".env", 100), F("src/Api/Huge.cs", 500_000), F("assets/logo.png", 20000),
    ];

    [Fact]
    public void Select_NeverPicksIgnoredSensitiveHugeOrTestFiles_ForCodeFocus()
    {
        var picked = CodeSampler.Select(Repo, SampleFocus.General, 50).Select(f => f.Path).ToList();
        Assert.DoesNotContain("node_modules/x/index.js", picked);
        Assert.DoesNotContain(".env", picked);
        Assert.DoesNotContain("src/Api/Huge.cs", picked);
        Assert.DoesNotContain("tests/Api/OrdersTests.cs", picked);
        Assert.DoesNotContain("assets/logo.png", picked);
        Assert.DoesNotContain("README.md", picked);
        Assert.Contains("src/Api/Controllers/OrdersController.cs", picked);
    }

    [Fact]
    public void Select_RespectsTheLimit_CoversDifferentFolders_AndIsDeterministic()
    {
        var a = CodeSampler.Select(Repo, SampleFocus.General, 4).Select(f => f.Path).ToList();
        var b = CodeSampler.Select(Repo, SampleFocus.General, 4).Select(f => f.Path).ToList();
        Assert.Equal(4, a.Count);
        Assert.Equal(a, b);
        Assert.True(a.Select(p => string.Join('/', p.Split('/').Take(2))).Distinct().Count() >= 3, "a amostra deve espalhar-se por módulos");
    }

    [Fact]
    public void Select_Security_PrefersAuthAndEntryFiles()
    {
        var picked = CodeSampler.Select(Repo, SampleFocus.Security, 3).Select(f => f.Path).ToList();
        Assert.Contains("src/Api/Controllers/AuthController.cs", picked);
    }

    [Fact]
    public void Select_SkipsGeneratedCode_AndRepeatedCopiesOfTheSameFile()
    {
        var files = new[]
        {
            F("api/Infra/Migrations/20260101_Init.cs", 40_000), F("api/Infra/Migrations/AppDbContextModelSnapshot.cs", 41_000), F("web/src/i18n/translations.js", 300_000 / 12),
            F("web/src/types/api.d.ts", 9000), F("designer/PbElement.vue", 7000), F("runner/PbElement.vue", 7000), F("api/Service.cs", 3000),
        };
        var picked = CodeSampler.Select(files, SampleFocus.General, 10).Select(f => f.Path).ToList();
        Assert.DoesNotContain(picked, p => p.Contains("Migrations") || p.Contains("i18n") || p.EndsWith(".d.ts"));
        Assert.Single(picked, p => p.EndsWith("PbElement.vue")); // cópia idêntica (mesmo nome e tamanho) só uma vez
        Assert.Contains("api/Service.cs", picked);
    }

    [Fact]
    public void Select_Tests_ReturnsOnlyTests_AndNoneReturnsNothing()
    {
        Assert.Equal(["tests/Api/OrdersTests.cs"], CodeSampler.Select(Repo, SampleFocus.Tests, 5).Select(f => f.Path));
        Assert.Empty(CodeSampler.Select(Repo, SampleFocus.None, 5));
        Assert.Empty(CodeSampler.Select([], SampleFocus.General, 5));
    }

    [Fact]
    public void KeyFiles_AreReadmeManifestsContainersAndPipelines_InThatOrder()
    {
        var files = new[] { F(".github/workflows/ci.yml"), F("Dockerfile"), F("src/Api/Api.csproj"), F("README.md"), F("src/Api/Program.cs"), F(".env") };
        Assert.Equal(["README.md", "src/Api/Api.csproj", "Dockerfile", ".github/workflows/ci.yml"], CodeSampler.KeyFiles(files, 10).Select(f => f.Path));
        Assert.Equal(2, CodeSampler.KeyFiles(files, 2).Count);
    }
}
