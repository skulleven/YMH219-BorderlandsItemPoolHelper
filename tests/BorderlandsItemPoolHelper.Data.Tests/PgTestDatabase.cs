using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging.Abstractions;
using Npgsql;
using Xunit;

namespace BorderlandsItemPoolHelper.Data.Tests;

public sealed class PgTestDatabase : IAsyncLifetime
{
    public const string EnvVarName = "BL2_TEST_PG";

    private NpgsqlDataSource? _dataSource;
    private string? _adminConnectionString;

    public NpgsqlDataSource DataSource =>
        _dataSource ?? throw new InvalidOperationException("DataSource has not been initialized. Call InitializeAsync first.");

    public string DatabaseName { get; } = "bl2helper_test_" + Guid.NewGuid().ToString("N");

    public static string LocateDatabaseDir()
    {
        var baseCandidate = Path.Combine(AppContext.BaseDirectory, "database");
        if (Directory.Exists(baseCandidate) && File.Exists(Path.Combine(baseCandidate, "001_schema.sql")))
        {
            return baseCandidate;
        }

        var current = new DirectoryInfo(AppContext.BaseDirectory);
        while (current is not null)
        {
            var candidate = Path.Combine(current.FullName, "database");
            if (Directory.Exists(candidate) && File.Exists(Path.Combine(candidate, "001_schema.sql")))
            {
                return candidate;
            }

            var direct = Path.Combine(current.FullName, "001_schema.sql");
            if (File.Exists(direct) && string.Equals(current.Name, "database", StringComparison.OrdinalIgnoreCase))
            {
                return current.FullName;
            }

            current = current.Parent;
        }

        throw new DirectoryNotFoundException(
            $"Could not locate the 'database' directory containing '001_schema.sql' starting from '{AppContext.BaseDirectory}'.");
    }

    public async Task InitializeAsync()
    {
        var adminConnectionString = Environment.GetEnvironmentVariable(EnvVarName);
        if (string.IsNullOrWhiteSpace(adminConnectionString))
        {
            throw new InvalidOperationException(
                $"Environment variable '{EnvVarName}' must be set to a PostgreSQL 18 admin connection string (no silent test skips allowed).");
        }

        _adminConnectionString = adminConnectionString;

        var adminBuilder = new NpgsqlConnectionStringBuilder(adminConnectionString);
        var adminDatabase = adminBuilder.Database;
        if (string.IsNullOrWhiteSpace(adminDatabase))
        {
            adminBuilder.Database = "postgres";
        }

        await using (var adminConnection = new NpgsqlConnection(adminBuilder.ConnectionString))
        {
            await adminConnection.OpenAsync(CancellationToken.None).ConfigureAwait(false);
            await using var createCommand = adminConnection.CreateCommand();
            createCommand.CommandText = $"CREATE DATABASE \"{DatabaseName}\" ENCODING 'UTF8' TEMPLATE template0;";
            await createCommand.ExecuteNonQueryAsync(CancellationToken.None).ConfigureAwait(false);
        }

        var testBuilder = new NpgsqlConnectionStringBuilder(adminConnectionString)
        {
            Database = DatabaseName,
            Pooling = false
        };

        _dataSource = NpgsqlDataSource.Create(testBuilder.ConnectionString);

        var migrator = new SqlMigrator(_dataSource, NullLogger<SqlMigrator>.Instance);
        await migrator.MigrateAsync(LocateDatabaseDir(), CancellationToken.None).ConfigureAwait(false);
    }

    public async Task DisposeAsync()
    {
        if (_dataSource is not null)
        {
            await _dataSource.DisposeAsync().ConfigureAwait(false);
            _dataSource = null;
        }

        if (string.IsNullOrWhiteSpace(_adminConnectionString))
        {
            return;
        }

        var adminBuilder = new NpgsqlConnectionStringBuilder(_adminConnectionString);
        if (string.IsNullOrWhiteSpace(adminBuilder.Database))
        {
            adminBuilder.Database = "postgres";
        }

        await using var adminConnection = new NpgsqlConnection(adminBuilder.ConnectionString);
        await adminConnection.OpenAsync(CancellationToken.None).ConfigureAwait(false);
        await using var dropCommand = adminConnection.CreateCommand();
        dropCommand.CommandText = $"DROP DATABASE IF EXISTS \"{DatabaseName}\" WITH (FORCE);";
        await dropCommand.ExecuteNonQueryAsync(CancellationToken.None).ConfigureAwait(false);
    }
}

