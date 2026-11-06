using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using Npgsql;

namespace BorderlandsItemPoolHelper.Data;

public sealed record SqlScript(string RelativeName, string FullPath, string Content, string Sha256Hex, bool IsSchemaScript);

public sealed class SqlMigrator
{
    private const string PoolsSubdirectory = "pools";

    private readonly NpgsqlDataSource _dataSource;
    private readonly ILogger<SqlMigrator> _logger;

    public SqlMigrator(NpgsqlDataSource dataSource, ILogger<SqlMigrator> logger)
    {
        ArgumentNullException.ThrowIfNull(dataSource);
        ArgumentNullException.ThrowIfNull(logger);
        _dataSource = dataSource;
        _logger = logger;
    }

    public static IReadOnlyList<SqlScript> DiscoverScripts(string databaseDir)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(databaseDir);

        if (!Directory.Exists(databaseDir))
        {
            throw new DirectoryNotFoundException($"Database directory not found: {databaseDir}");
        }

        var scripts = new List<SqlScript>();

        foreach (var file in EnumerateSqlFiles(databaseDir))
        {
            var fileName = Path.GetFileName(file);
            scripts.Add(CreateScript(fileName, file, isSchemaScript: fileName.StartsWith('0')));
        }

        var poolsDir = Path.Combine(databaseDir, PoolsSubdirectory);
        if (Directory.Exists(poolsDir))
        {
            foreach (var file in EnumerateSqlFiles(poolsDir))
            {
                var relativeName = PoolsSubdirectory + "/" + Path.GetFileName(file);
                scripts.Add(CreateScript(relativeName, file, isSchemaScript: false));
            }
        }

        return scripts;
    }

    public async Task MigrateAsync(string databaseDir, CancellationToken ct)
    {
        var scripts = DiscoverScripts(databaseDir);

        await using var conn = await _dataSource.OpenConnectionAsync(ct).ConfigureAwait(false);
        await EnsureMigrationTableAsync(conn, ct).ConfigureAwait(false);

        foreach (var script in scripts)
        {
            ct.ThrowIfCancellationRequested();

            var appliedChecksum = await GetAppliedChecksumAsync(conn, script.RelativeName, ct).ConfigureAwait(false);

            if (appliedChecksum is not null)
            {
                if (string.Equals(appliedChecksum, script.Sha256Hex, StringComparison.Ordinal))
                {
#pragma warning disable CA1848
                    _logger.LogInformation("Skipping already applied script '{ScriptName}'.", script.RelativeName);
#pragma warning restore CA1848
                    continue;
                }

                if (script.IsSchemaScript)
                {
                    throw new InvalidOperationException(
                        $"Immutable schema script '{script.RelativeName}' has been modified after being applied.");
                }
            }

            await ApplyScriptAsync(conn, script, ct).ConfigureAwait(false);
        }
    }

    private static IEnumerable<string> EnumerateSqlFiles(string directory)
    {
        return Directory.EnumerateFiles(directory, "*.sql", SearchOption.TopDirectoryOnly)
            .OrderBy(Path.GetFileName, StringComparer.Ordinal);
    }

    private static SqlScript CreateScript(string relativeName, string fullPath, bool isSchemaScript)
    {
        var content = File.ReadAllText(fullPath, Encoding.UTF8);
        var sha256Hex = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(content)));
        return new SqlScript(relativeName, fullPath, content, sha256Hex, isSchemaScript);
    }

    private static async Task EnsureMigrationTableAsync(NpgsqlConnection conn, CancellationToken ct)
    {
        const string ddl =
            "CREATE SCHEMA IF NOT EXISTS bl2; " +
            "CREATE TABLE IF NOT EXISTS bl2.schema_migration (" +
            "script_name text PRIMARY KEY, " +
            "checksum text NOT NULL, " +
            "applied_at timestamptz NOT NULL DEFAULT now());";

        await using var cmd = new NpgsqlCommand(ddl, conn);
        await cmd.ExecuteNonQueryAsync(ct).ConfigureAwait(false);
    }

    private static async Task<string?> GetAppliedChecksumAsync(NpgsqlConnection conn, string scriptName, CancellationToken ct)
    {
        const string sql = "SELECT checksum FROM bl2.schema_migration WHERE script_name = @name;";

        await using var cmd = new NpgsqlCommand(sql, conn);
        cmd.Parameters.AddWithValue("name", scriptName);

        var result = await cmd.ExecuteScalarAsync(ct).ConfigureAwait(false);
        return result as string;
    }

    private async Task ApplyScriptAsync(NpgsqlConnection conn, SqlScript script, CancellationToken ct)
    {
        await using var tx = await conn.BeginTransactionAsync(ct).ConfigureAwait(false);

        try
        {
            await using (var scriptCmd = new NpgsqlCommand(script.Content, conn, tx))
            {
                await scriptCmd.ExecuteNonQueryAsync(ct).ConfigureAwait(false);
            }

            const string upsert =
                "INSERT INTO bl2.schema_migration (script_name, checksum, applied_at) " +
                "VALUES (@name, @sum, now()) " +
                "ON CONFLICT (script_name) DO UPDATE SET checksum = EXCLUDED.checksum, applied_at = now();";

            await using (var upsertCmd = new NpgsqlCommand(upsert, conn, tx))
            {
                upsertCmd.Parameters.AddWithValue("name", script.RelativeName);
                upsertCmd.Parameters.AddWithValue("sum", script.Sha256Hex);
                await upsertCmd.ExecuteNonQueryAsync(ct).ConfigureAwait(false);
            }

            await tx.CommitAsync(ct).ConfigureAwait(false);

#pragma warning disable CA1848
            _logger.LogInformation("Applied SQL script '{ScriptName}'.", script.RelativeName);
#pragma warning restore CA1848
        }
        catch (Exception ex)
        {
            try
            {
                await tx.RollbackAsync(ct).ConfigureAwait(false);
            }
            catch (Exception rollbackEx)
            {
#pragma warning disable CA1848
                _logger.LogError(rollbackEx, "Failed to roll back transaction for script '{ScriptName}'.", script.RelativeName);
#pragma warning restore CA1848
            }

#pragma warning disable CA1848
            _logger.LogError(ex, "Failed executing SQL script '{ScriptName}'.", script.RelativeName);
#pragma warning restore CA1848

            throw new InvalidOperationException(
                $"Failed executing SQL script '{script.RelativeName}': {ex.Message}", ex);
        }
    }
}

