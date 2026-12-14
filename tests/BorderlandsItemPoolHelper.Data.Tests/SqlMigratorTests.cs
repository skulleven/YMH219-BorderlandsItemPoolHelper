using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using BorderlandsItemPoolHelper.Data;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Logging.Abstractions;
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
        SqliteConnection.ClearAllPools();
        try
        {
            if (Directory.Exists(_root))
            {
                Directory.Delete(_root, recursive: true);
            }
        }
        catch (IOException)
        {
            // Best-effort cleanup of temp directory.
        }
        catch (UnauthorizedAccessException)
        {
            // Best-effort cleanup of temp directory.
        }
    }

    private SqliteConnectionFactory CreateFactory() =>
        new SqliteConnectionFactory($"Data Source={Path.Combine(_root, "dummy.db")}");

    private string CreateDatabasePath() => Path.Combine(_root, "live-" + Guid.NewGuid().ToString("N") + ".db");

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
        var missing = Path.Combine(_root, "does-not-exist-" + Guid.NewGuid().ToString("N"));
        Assert.Throws<DirectoryNotFoundException>(() => SqlMigrator.DiscoverScripts(missing));
    }

    [Fact]
    public void DiscoverScripts_NoSqlFiles_ReturnsEmpty()
    {
        var dir = Path.Combine(_root, "nofiles-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);

        var scripts = SqlMigrator.DiscoverScripts(dir);

        Assert.Empty(scripts);
    }

    [Fact]
    public void DiscoverScripts_OrdersByRelativeName()
    {
        var dir = Path.Combine(_root, "ordered-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        File.WriteAllText(Path.Combine(dir, "003_c.sql"), "SELECT 3;");
        File.WriteAllText(Path.Combine(dir, "001_a.sql"), "SELECT 1;");
        File.WriteAllText(Path.Combine(dir, "002_b.sql"), "SELECT 2;");

        var scripts = SqlMigrator.DiscoverScripts(dir);

        Assert.Equal(["001_a.sql", "002_b.sql", "003_c.sql"], scripts.Select(s => s.RelativeName).ToArray());
    }

    [Fact]
    public void DiscoverScripts_IncludesPoolsSubdirectorySqlFilesAfterRoot()
    {
        var dir = Path.Combine(_root, "pools-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        var pools = Path.Combine(dir, "pools");
        Directory.CreateDirectory(pools);
        File.WriteAllText(Path.Combine(dir, "001_init.sql"), "SELECT 1;");
        File.WriteAllText(Path.Combine(pools, "101_seed.sql"), "SELECT 2;");

        var scripts = SqlMigrator.DiscoverScripts(dir);

        Assert.Equal(2, scripts.Count);
        Assert.Equal("001_init.sql", scripts[0].RelativeName);
        Assert.Equal("pools/101_seed.sql", scripts[1].RelativeName);
    }

    [Fact]
    public void DiscoverScripts_IgnoresNonSqlFiles()
    {
        var dir = Path.Combine(_root, "nonsql-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        File.WriteAllText(Path.Combine(dir, "001_init.sql"), "SELECT 1;");
        File.WriteAllText(Path.Combine(dir, "notes.txt"), "ignore me");
        File.WriteAllText(Path.Combine(dir, "readme.md"), "# ignore");

        var scripts = SqlMigrator.DiscoverScripts(dir);

        Assert.Single(scripts);
        Assert.Equal("001_init.sql", scripts[0].RelativeName);
    }

    [Fact]
    public void DiscoverScripts_PopulatesContentAndFullPath()
    {
        var dir = Path.Combine(_root, "content-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        var file = Path.Combine(dir, "001_init.sql");
        const string body = "CREATE TABLE x (id INTEGER);";
        File.WriteAllText(file, body);

        var scripts = SqlMigrator.DiscoverScripts(dir);

        Assert.Single(scripts);
        Assert.Equal(body, scripts[0].Content);
        Assert.Equal(file, scripts[0].FullPath);
    }

    [Fact]
    public void DiscoverScripts_ComputesSha256Hex()
    {
        var dir = Path.Combine(_root, "sha-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        var file = Path.Combine(dir, "001_init.sql");
        const string body = "SELECT 1;";
        File.WriteAllText(file, body);

        var scripts = SqlMigrator.DiscoverScripts(dir);

        Assert.Single(scripts);
        var expected = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(body)));
        Assert.Equal(expected, scripts[0].Sha256Hex);
    }

    [Fact]
    public void DiscoverScripts_SameContentSameHash()
    {
        var dir = Path.Combine(_root, "samehash-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        File.WriteAllText(Path.Combine(dir, "001_a.sql"), "SELECT 42;");
        File.WriteAllText(Path.Combine(dir, "002_b.sql"), "SELECT 42;");

        var scripts = SqlMigrator.DiscoverScripts(dir);

        Assert.Equal(2, scripts.Count);
        Assert.Equal(scripts[0].Sha256Hex, scripts[1].Sha256Hex);
    }

    [Fact]
    public void DiscoverScripts_DifferentContentDifferentHash()
    {
        var dir = Path.Combine(_root, "diffhash-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        File.WriteAllText(Path.Combine(dir, "001_a.sql"), "SELECT 42;");
        File.WriteAllText(Path.Combine(dir, "002_b.sql"), "SELECT 43;");

        var scripts = SqlMigrator.DiscoverScripts(dir);

        Assert.Equal(2, scripts.Count);
        Assert.NotEqual(scripts[0].Sha256Hex, scripts[1].Sha256Hex);
    }

    [Fact]
    public void DiscoverScripts_IsSchemaScript_TrueForSchemaNamedFiles()
    {
        var dir = Path.Combine(_root, "schemaflag-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        File.WriteAllText(Path.Combine(dir, "001_init.sql"), "SELECT 1;");

        var scripts = SqlMigrator.DiscoverScripts(dir);

        Assert.Single(scripts);
        Assert.True(scripts[0].IsSchemaScript);
    }

    [Fact]
    public void DiscoverScripts_IsSchemaScript_FalseForPoolsFiles()
    {
        var dir = Path.Combine(_root, "schemaflagpools-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        var pools = Path.Combine(dir, "pools");
        Directory.CreateDirectory(pools);
        File.WriteAllText(Path.Combine(pools, "101_seed.sql"), "SELECT 1;");

        var scripts = SqlMigrator.DiscoverScripts(dir);

        Assert.Single(scripts);
        Assert.False(scripts[0].IsSchemaScript);
    }

    [Fact]
    public void DiscoverScripts_HandlesEmptyFile()
    {
        var dir = Path.Combine(_root, "emptyfile-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        File.WriteAllText(Path.Combine(dir, "001_init.sql"), string.Empty);

        var scripts = SqlMigrator.DiscoverScripts(dir);

        Assert.Single(scripts);
        Assert.Equal(string.Empty, scripts[0].Content);
        Assert.False(string.IsNullOrEmpty(scripts[0].Sha256Hex));
    }

    [Fact]
    public void Constructor_NullConnectionFactory_ThrowsArgumentNullException()
    {
        Assert.Throws<ArgumentNullException>(() => new SqlMigrator(null!, NullLogger<SqlMigrator>.Instance));
    }

    [Fact]
    public void Constructor_NullLogger_ThrowsArgumentNullException()
    {
        Assert.Throws<ArgumentNullException>(() => new SqlMigrator(CreateFactory(), null!));
    }

    [Fact]
    public void Constructor_ValidArguments_DoesNotThrow()
    {
        var migrator = new SqlMigrator(CreateFactory(), NullLogger<SqlMigrator>.Instance);
        Assert.NotNull(migrator);
    }

    [Fact]
    public async Task MigrateAsync_NullDatabaseDir_ThrowsArgumentNullException()
    {
        var migrator = new SqlMigrator(CreateFactory(), NullLogger<SqlMigrator>.Instance);
        await Assert.ThrowsAsync<ArgumentNullException>(() => migrator.MigrateAsync(null!, CancellationToken.None));
    }

    [Fact]
    public async Task MigrateAsync_EmptyString_ThrowsArgumentException()
    {
        var migrator = new SqlMigrator(CreateFactory(), NullLogger<SqlMigrator>.Instance);
        await Assert.ThrowsAsync<ArgumentException>(() => migrator.MigrateAsync(string.Empty, CancellationToken.None));
    }

    [Fact]
    public async Task MigrateAsync_MissingDirectory_ThrowsDirectoryNotFoundException()
    {
        var migrator = new SqlMigrator(CreateFactory(), NullLogger<SqlMigrator>.Instance);
        var missing = Path.Combine(_root, "missing-migrate-" + Guid.NewGuid().ToString("N"));
        await Assert.ThrowsAsync<DirectoryNotFoundException>(() => migrator.MigrateAsync(missing, CancellationToken.None));
    }

    [Fact]
    public async Task MigrateAsync_AppliesScriptsAndSkipsUnchangedOnSecondRun()
    {
        var dbPath = CreateDatabasePath();
        var factory = new SqliteConnectionFactory($"Data Source={dbPath}");
        var dir = Path.Combine(_root, "live1-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        var pools = Path.Combine(dir, "pools");
        Directory.CreateDirectory(pools);
        File.WriteAllText(Path.Combine(dir, "001_init.sql"), "CREATE TABLE t (id INTEGER PRIMARY KEY, val TEXT);");
        File.WriteAllText(Path.Combine(pools, "101_seed.sql"), "INSERT INTO t (id, val) VALUES (1, 'a') ON CONFLICT(id) DO UPDATE SET val = excluded.val;");

        var migrator = new SqlMigrator(factory, NullLogger<SqlMigrator>.Instance);
        await migrator.MigrateAsync(dir, CancellationToken.None);
        await migrator.MigrateAsync(dir, CancellationToken.None);

        await using var conn = await factory.OpenConnectionAsync(CancellationToken.None);

        await using (var cmd = conn.CreateCommand())
        {
            cmd.CommandText = "SELECT val FROM t WHERE id = 1;";
            Assert.Equal("a", await cmd.ExecuteScalarAsync() as string);
        }

        await using (var cmd = conn.CreateCommand())
        {
            cmd.CommandText = "SELECT COUNT(*) FROM schema_migration;";
            var count = Convert.ToInt64(await cmd.ExecuteScalarAsync(), CultureInfo.InvariantCulture);
            Assert.Equal(2L, count);
        }
    }

    [Fact]
    public async Task MigrateAsync_ModifiedImmutableSchemaScript_ThrowsInvalidOperationException()
    {
        var dbPath = CreateDatabasePath();
        var factory = new SqliteConnectionFactory($"Data Source={dbPath}");
        var dir = Path.Combine(_root, "live2-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        var schemaFile = Path.Combine(dir, "001_init.sql");
        File.WriteAllText(schemaFile, "CREATE TABLE t (id INTEGER PRIMARY KEY);");

        var migrator = new SqlMigrator(factory, NullLogger<SqlMigrator>.Instance);
        await migrator.MigrateAsync(dir, CancellationToken.None);

        File.WriteAllText(schemaFile, "CREATE TABLE t (id INTEGER PRIMARY KEY, extra TEXT);");

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => migrator.MigrateAsync(dir, CancellationToken.None));
        Assert.Contains("001_init.sql", ex.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task MigrateAsync_ModifiedPoolScript_ReappliesScript()
    {
        var dbPath = CreateDatabasePath();
        var factory = new SqliteConnectionFactory($"Data Source={dbPath}");
        var dir = Path.Combine(_root, "live3-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        var pools = Path.Combine(dir, "pools");
        Directory.CreateDirectory(pools);
        File.WriteAllText(Path.Combine(dir, "001_init.sql"), "CREATE TABLE t (id INTEGER PRIMARY KEY, val TEXT);");
        var seedFile = Path.Combine(pools, "101_seed.sql");
        File.WriteAllText(seedFile, "INSERT INTO t (id, val) VALUES (1, 'a') ON CONFLICT(id) DO UPDATE SET val = excluded.val;");

        var migrator = new SqlMigrator(factory, NullLogger<SqlMigrator>.Instance);
        await migrator.MigrateAsync(dir, CancellationToken.None);

        File.WriteAllText(seedFile, "INSERT INTO t (id, val) VALUES (1, 'b') ON CONFLICT(id) DO UPDATE SET val = excluded.val;");
        await migrator.MigrateAsync(dir, CancellationToken.None);

        await using var conn = await factory.OpenConnectionAsync(CancellationToken.None);
        await using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT val FROM t WHERE id = 1;";
        Assert.Equal("b", await cmd.ExecuteScalarAsync() as string);
    }

    [Fact]
    public async Task MigrateAsync_FailingScript_RollsBackTransactionAndRethrowsWithScriptName()
    {
        var dbPath = CreateDatabasePath();
        var factory = new SqliteConnectionFactory($"Data Source={dbPath}");
        var dir = Path.Combine(_root, "live4-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        var pools = Path.Combine(dir, "pools");
        Directory.CreateDirectory(pools);
        File.WriteAllText(Path.Combine(dir, "001_init.sql"), "CREATE TABLE t (id INTEGER PRIMARY KEY);");
        File.WriteAllText(Path.Combine(pools, "101_bad.sql"), "INSERT INTO t (id) VALUES (1); INSERT INTO nonexistent_table (id) VALUES (2);");

        var migrator = new SqlMigrator(factory, NullLogger<SqlMigrator>.Instance);

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => migrator.MigrateAsync(dir, CancellationToken.None));
        Assert.Contains("pools/101_bad.sql", ex.Message, StringComparison.Ordinal);

        await using var conn = await factory.OpenConnectionAsync(CancellationToken.None);
        await using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT COUNT(*) FROM t;";
        var count = Convert.ToInt64(await cmd.ExecuteScalarAsync(), CultureInfo.InvariantCulture);
        Assert.Equal(0L, count);
    }
}
