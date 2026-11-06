using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using BorderlandsItemPoolHelper.Data;
using Microsoft.Extensions.Logging.Abstractions;
using Npgsql;
using Xunit;

namespace BorderlandsItemPoolHelper.Data.Tests;

public sealed class SqlMigratorTests : IDisposable
{
    private readonly string _root;

    public SqlMigratorTests()
    {
        _root = Path.Combine(Path.GetTempPath(), "biphelper-sqlmigrator-tests-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_root);
    }

    public void Dispose()
    {
        try
        {
            if (Directory.Exists(_root))
            {
                Directory.Delete(_root, recursive: true);
            }
        }
        catch (IOException)
        {
            // Best-effort cleanup of temp directory; do not mask test failures.
        }
        catch (UnauthorizedAccessException)
        {
            // Best-effort cleanup of temp directory; do not mask test failures.
        }
    }

    private string CreateDatabaseDir()
    {
        string dir = Path.Combine(_root, "database");
        Directory.CreateDirectory(dir);
        return dir;
    }

    private static void WriteFile(string dir, string relativeName, string content)
    {
        string full = Path.Combine(dir, relativeName.Replace('/', Path.DirectorySeparatorChar));
        string? parent = Path.GetDirectoryName(full);
        if (!string.IsNullOrEmpty(parent))
        {
            Directory.CreateDirectory(parent);
        }

        File.WriteAllText(full, content);
    }

    [Fact]
    public void DiscoverScripts_NullDatabaseDir_ThrowsArgumentNullException()
    {
        Assert.Throws<ArgumentNullException>(() => SqlMigrator.DiscoverScripts(null!));
    }

    [Fact]
    public void DiscoverScripts_EmptyString_ThrowsArgumentException()
    {
        Assert.Throws<ArgumentException>(() => SqlMigrator.DiscoverScripts(string.Empty));
    }

    [Fact]
    public void DiscoverScripts_Whitespace_ThrowsArgumentException()
    {
        Assert.Throws<ArgumentException>(() => SqlMigrator.DiscoverScripts("   "));
    }

    [Fact]
    public void DiscoverScripts_MissingDirectory_ThrowsDirectoryNotFoundException()
    {
        string missing = Path.Combine(_root, "does-not-exist");
        Assert.Throws<DirectoryNotFoundException>(() => SqlMigrator.DiscoverScripts(missing));
    }

    [Fact]
    public void DiscoverScripts_NoSqlFiles_ReturnsEmpty()
    {
        string dir = CreateDatabaseDir();
        WriteFile(dir, "readme.txt", "not sql");

        IReadOnlyList<SqlScript> scripts = SqlMigrator.DiscoverScripts(dir);

        Assert.Empty(scripts);
    }

    [Fact]
    public void DiscoverScripts_OrdersByRelativeName()
    {
        string dir = CreateDatabaseDir();
        WriteFile(dir, "002_second.sql", "SELECT 2;");
        WriteFile(dir, "001_first.sql", "SELECT 1;");
        WriteFile(dir, "010_tenth.sql", "SELECT 10;");

        IReadOnlyList<SqlScript> scripts = SqlMigrator.DiscoverScripts(dir);

        string[] expected = ["001_first.sql", "002_second.sql", "010_tenth.sql"];
        Assert.Equal(expected, scripts.Select(s => s.RelativeName).ToArray());
    }

    [Fact]
    public void DiscoverScripts_IncludesPoolsSubdirectorySqlFilesAfterRoot()
    {
        string dir = CreateDatabaseDir();
        WriteFile(dir, "001_top.sql", "SELECT 1;");
        WriteFile(dir, "pools/101_nested.sql", "SELECT 2;");

        IReadOnlyList<SqlScript> scripts = SqlMigrator.DiscoverScripts(dir);

        Assert.Equal(2, scripts.Count);
        Assert.Equal("001_top.sql", scripts[0].RelativeName);
        Assert.Equal("pools/101_nested.sql", scripts[1].RelativeName);
    }

    [Fact]
    public void DiscoverScripts_IgnoresNonSqlFiles()
    {
        string dir = CreateDatabaseDir();
        WriteFile(dir, "001_a.sql", "SELECT 1;");
        WriteFile(dir, "002_b.txt", "nope");
        WriteFile(dir, "003_c.sql.bak", "nope");

        IReadOnlyList<SqlScript> scripts = SqlMigrator.DiscoverScripts(dir);

        Assert.Single(scripts);
        Assert.Equal("001_a.sql", scripts[0].RelativeName);
    }

    [Fact]
    public void DiscoverScripts_PopulatesContentAndFullPath()
    {
        string dir = CreateDatabaseDir();
        const string content = "CREATE TABLE t (id INT);";
        WriteFile(dir, "001_schema.sql", content);

        SqlScript script = Assert.Single(SqlMigrator.DiscoverScripts(dir));

        Assert.Equal(content, script.Content);
        Assert.True(File.Exists(script.FullPath));
        Assert.Equal(Path.GetFullPath(Path.Combine(dir, "001_schema.sql")), Path.GetFullPath(script.FullPath));
    }

    [Fact]
    public void DiscoverScripts_ComputesSha256Hex()
    {
        string dir = CreateDatabaseDir();
        WriteFile(dir, "001_schema.sql", "abc");

        SqlScript script = Assert.Single(SqlMigrator.DiscoverScripts(dir));

        // SHA-256 of "abc"
        const string expected = "ba7816bf8f01cfea414140de5dae2223b00361a396177a9cb410ff61f20015ad";
        Assert.Equal(expected, script.Sha256Hex);
        Assert.Equal(64, script.Sha256Hex.Length);
    }

    [Fact]
    public void DiscoverScripts_SameContentSameHash()
    {
        string dir = CreateDatabaseDir();
        WriteFile(dir, "001_a.sql", "same");
        WriteFile(dir, "002_b.sql", "same");

        IReadOnlyList<SqlScript> scripts = SqlMigrator.DiscoverScripts(dir);

        Assert.Equal(2, scripts.Count);
        Assert.Equal(scripts[0].Sha256Hex, scripts[1].Sha256Hex);
    }

    [Fact]
    public void DiscoverScripts_DifferentContentDifferentHash()
    {
        string dir = CreateDatabaseDir();
        WriteFile(dir, "001_a.sql", "one");
        WriteFile(dir, "002_b.sql", "two");

        IReadOnlyList<SqlScript> scripts = SqlMigrator.DiscoverScripts(dir);

        Assert.Equal(2, scripts.Count);
        Assert.NotEqual(scripts[0].Sha256Hex, scripts[1].Sha256Hex);
    }

    [Fact]
    public void DiscoverScripts_IsSchemaScript_TrueForSchemaNamedFiles()
    {
        string dir = CreateDatabaseDir();
        WriteFile(dir, "001_schema.sql", "CREATE TABLE t (id INT);");

        SqlScript script = Assert.Single(SqlMigrator.DiscoverScripts(dir));

        Assert.True(script.IsSchemaScript);
    }

    [Fact]
    public void DiscoverScripts_IsSchemaScript_FalseForPoolsFiles()
    {
        string dir = CreateDatabaseDir();
        WriteFile(dir, "pools/101_seed.sql", "INSERT INTO t VALUES (1);");

        SqlScript script = Assert.Single(SqlMigrator.DiscoverScripts(dir));

        Assert.False(script.IsSchemaScript);
    }

    [Fact]
    public void DiscoverScripts_HandlesEmptyFile()
    {
        string dir = CreateDatabaseDir();
        WriteFile(dir, "001_empty.sql", string.Empty);

        SqlScript script = Assert.Single(SqlMigrator.DiscoverScripts(dir));

        Assert.Equal(string.Empty, script.Content);
        Assert.Equal(64, script.Sha256Hex.Length);
    }

    [Fact]
    public void Constructor_NullDataSource_ThrowsArgumentNullException()
    {
        Assert.Throws<ArgumentNullException>(() =>
            new SqlMigrator(null!, NullLogger<SqlMigrator>.Instance));
    }

    [Fact]
    public void Constructor_NullLogger_ThrowsArgumentNullException()
    {
        using var ds = NpgsqlDataSource.Create("Host=localhost;Database=dummy");
        Assert.Throws<ArgumentNullException>(() => new SqlMigrator(ds, null!));
    }

    [Fact]
    public void Constructor_ValidArguments_DoesNotThrow()
    {
        using var ds = NpgsqlDataSource.Create("Host=localhost;Database=dummy");
        var migrator = new SqlMigrator(ds, NullLogger<SqlMigrator>.Instance);
        Assert.NotNull(migrator);
    }

    [Fact]
    public async Task MigrateAsync_NullDatabaseDir_ThrowsArgumentNullException()
    {
        using var ds = NpgsqlDataSource.Create("Host=localhost;Database=dummy");
        var migrator = new SqlMigrator(ds, NullLogger<SqlMigrator>.Instance);

        await Assert.ThrowsAsync<ArgumentNullException>(() =>
            migrator.MigrateAsync(null!, CancellationToken.None));
    }

    [Fact]
    public async Task MigrateAsync_EmptyString_ThrowsArgumentException()
    {
        using var ds = NpgsqlDataSource.Create("Host=localhost;Database=dummy");
        var migrator = new SqlMigrator(ds, NullLogger<SqlMigrator>.Instance);

        await Assert.ThrowsAsync<ArgumentException>(() =>
            migrator.MigrateAsync(string.Empty, CancellationToken.None));
    }

    [Fact]
    public async Task MigrateAsync_MissingDirectory_ThrowsDirectoryNotFoundException()
    {
        using var ds = NpgsqlDataSource.Create("Host=localhost;Database=dummy");
        var migrator = new SqlMigrator(ds, NullLogger<SqlMigrator>.Instance);
        string missing = Path.Combine(_root, "missing-dir");

        await Assert.ThrowsAsync<DirectoryNotFoundException>(() =>
            migrator.MigrateAsync(missing, CancellationToken.None));
    }
}

