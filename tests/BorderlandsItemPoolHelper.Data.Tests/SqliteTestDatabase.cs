using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace BorderlandsItemPoolHelper.Data.Tests;

public sealed class SqliteTestDatabase : IAsyncLifetime
{
    private readonly string _databasePath;
    private SqliteConnectionFactory? _connectionFactory;

    public SqliteTestDatabase()
    {
        _databasePath = Path.Combine(
            Path.GetTempPath(),
            "bl2helper_test_" + Guid.NewGuid().ToString("N") + ".db");
    }

    public string DatabasePath => _databasePath;

    public SqliteConnectionFactory ConnectionFactory =>
        _connectionFactory ?? throw new InvalidOperationException(
            "The test database has not been initialized. Call InitializeAsync first.");

    public static string LocateDatabaseDir()
    {
        var current = new DirectoryInfo(AppContext.BaseDirectory);

        while (current is not null)
        {
            var candidate = Path.Combine(current.FullName, "database", "001_schema.sql");
            if (File.Exists(candidate))
            {
                return Path.Combine(current.FullName, "database");
            }

            current = current.Parent;
        }

        throw new DirectoryNotFoundException(
            "Could not locate the database directory containing 001_schema.sql starting from '" +
            AppContext.BaseDirectory + "'.");
    }

    public async Task InitializeAsync()
    {
        var connectionString = $"Data Source={_databasePath}";
        _connectionFactory = new SqliteConnectionFactory(connectionString);
        var migrator = new SqlMigrator(_connectionFactory, NullLogger<SqlMigrator>.Instance);
        await migrator.MigrateAsync(LocateDatabaseDir(), CancellationToken.None).ConfigureAwait(false);
    }

    public Task DisposeAsync()
    {
        SqliteConnection.ClearAllPools();

        TryDelete(_databasePath);
        TryDelete(_databasePath + "-wal");
        TryDelete(_databasePath + "-shm");

        return Task.CompletedTask;
    }

    private static void TryDelete(string path)
    {
        try
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
        catch (IOException)
        {
            // Best-effort cleanup of temporary database files.
        }
        catch (UnauthorizedAccessException)
        {
            // Best-effort cleanup of temporary database files.
        }
    }
}

