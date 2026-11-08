using MidnightCommit.Api.Infrastructure.Configuration;

namespace MidnightCommit.Api.Tests;

public sealed class DotEnvTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "midnightcommit-dotenv-" + Guid.NewGuid().ToString("N"));

    public DotEnvTests() => Directory.CreateDirectory(_root);

    public void Dispose() => Directory.Delete(_root, recursive: true);

    [Fact]
    public void Parse_HandlesCommentsExportQuotesAndInlineComments()
    {
        var values = DotEnv.Parse(new[]
        {
            "# commento",
            "",
            "Igdb__ClientId=abc123",
            "export Igdb__ClientSecret = s3cr3t # commento in linea",
            "SINGLE='letterale # non è un commento'",
            "DOUBLE=\"riga1\\nriga2 \\\"citata\\\"\"",
            "URL=http://localhost:4200/#/x",
            "EMPTY=",
        });

        Assert.Equal("abc123", values["Igdb__ClientId"]);
        Assert.Equal("s3cr3t", values["Igdb__ClientSecret"]);
        Assert.Equal("letterale # non è un commento", values["SINGLE"]);
        Assert.Equal("riga1\nriga2 \"citata\"", values["DOUBLE"]);
        Assert.Equal("http://localhost:4200/#/x", values["URL"]);
        Assert.Equal("", values["EMPTY"]);
    }

    [Theory]
    [InlineData("SEGRETO_SENZA_UGUALE")]
    [InlineData("=SEGRETO")]
    [InlineData("1CHIAVE=SEGRETO")]
    [InlineData("CHIAVE-CON-TRATTINI=SEGRETO")]
    [InlineData("APERTO=\"SEGRETO senza chiusura")]
    public void Parse_InvalidLine_ThrowsWithoutLeakingContent(string line)
    {
        var ex = Assert.Throws<FormatException>(() => DotEnv.Parse(new[] { "# ok", line }));

        Assert.Contains("riga 2", ex.Message);
        Assert.DoesNotContain("SEGRETO", ex.Message);
    }

    [Fact]
    public void Load_DoesNotOverrideExistingVariablesAndSkipsEmptyValues()
    {
        var prefix = "MIDNIGHTCOMMIT_TEST_" + Guid.NewGuid().ToString("N")[..8] + "_";
        var path = Path.Combine(_root, ".env");
        File.WriteAllLines(path, new[] { $"{prefix}NEW=dal-file", $"{prefix}EXISTING=dal-file", $"{prefix}EMPTY=" });
        Environment.SetEnvironmentVariable($"{prefix}EXISTING", "dall-ambiente");

        try
        {
            var result = DotEnv.Load(path);

            Assert.Equal("dal-file", Environment.GetEnvironmentVariable($"{prefix}NEW"));
            Assert.Equal("dall-ambiente", Environment.GetEnvironmentVariable($"{prefix}EXISTING"));
            Assert.Null(Environment.GetEnvironmentVariable($"{prefix}EMPTY"));
            Assert.Equal(1, result.Loaded);
            Assert.Equal(1, result.SkippedExisting);
        }
        finally
        {
            foreach (var suffix in new[] { "NEW", "EXISTING", "EMPTY" })
            {
                Environment.SetEnvironmentVariable(prefix + suffix, null);
            }
        }
    }

    [Fact]
    public void Find_WalksUpFromBinaryFolderToBackendRoot()
    {
        // backend/ (MidnightCommit.slnx, .env) → src/MidnightCommit.Api/bin/Debug/net10.0
        File.WriteAllText(Path.Combine(_root, DotEnv.BackendRootMarker), "");
        File.WriteAllText(Path.Combine(_root, ".env"), "A=1");
        var bin = Directory.CreateDirectory(Path.Combine(_root, "src", "MidnightCommit.Api", "bin", "Debug", "net10.0")).FullName;
        var elsewhere = Directory.CreateDirectory(Path.Combine(_root, "..", "altrove-" + Guid.NewGuid().ToString("N"))).FullName;

        try
        {
            Assert.Equal(Path.Combine(_root, ".env"), DotEnv.Find(elsewhere, bin));
        }
        finally
        {
            Directory.Delete(elsewhere);
        }
    }

    [Fact]
    public void Find_WithoutBackendRoot_ChecksOnlyBinaryFolder()
    {
        // Un .env in una cartella genitore NON deve essere caricato se manca la radice del backend.
        File.WriteAllText(Path.Combine(_root, ".env"), "A=1");
        var app = Directory.CreateDirectory(Path.Combine(_root, "publish")).FullName;
        var cwd = Directory.CreateDirectory(Path.Combine(_root, "cwd")).FullName;

        Assert.Null(DotEnv.Find(cwd, app));

        File.WriteAllText(Path.Combine(app, ".env"), "A=1");
        Assert.Equal(Path.Combine(app, ".env"), DotEnv.Find(cwd, app));
    }

    [Fact]
    public void Find_PrefersCurrentDirectory()
    {
        var cwd = Directory.CreateDirectory(Path.Combine(_root, "cwd")).FullName;
        File.WriteAllText(Path.Combine(cwd, ".env"), "A=1");

        Assert.Equal(Path.Combine(cwd, ".env"), DotEnv.Find(cwd, _root));
    }
}
