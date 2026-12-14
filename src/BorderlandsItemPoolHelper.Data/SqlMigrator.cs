using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Logging;

namespace BorderlandsItemPoolHelper.Data;

public sealed record SqlScript(string RelativeName, string FullPath, string Content, string Sha256Hex, bool IsSchemaScript);

public sealed class SqlMigrator
{
    private readonly SqliteConnectionFactory _connectionFactory;
    private readonly ILogger<SqlMigrator> _logger;

    public SqlMigrator(SqliteConnectionFactory connectionFactory, ILogger<SqlMigrator> logger)
    {
        ArgumentNullException.ThrowIfNull(connectionFactory);
        ArgumentNullException.ThrowIfNull(logger);
        _connectionFactory = connectionFactory;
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

        var topLevel = Directory.EnumerateFiles(databaseDir, "*.sql", SearchOption.TopDirectoryOnly)
            .OrderBy(Path.GetFileName, StringComparer.Ordinal)
            .Select(file => CreateScript(Path.GetFileName(file), file, isSchemaScript: Path.GetFileName(file).StartsWith('0')));
        scripts.AddRange(topLevel);

        var poolsDir = Path.Combine(databaseDir, "pools");
        if (Directory.Exists(poolsDir))
        {
            var poolScripts = Directory.EnumerateFiles(poolsDir, "*.sql", SearchOption.TopDirectoryOnly)
                .OrderBy(Path.GetFileName, StringComparer.Ordinal)
                .Select(file => CreateScript("pools/" + Path.GetFileName(file), file, isSchemaScript: false));
            scripts.AddRange(poolScripts);
        }

        return scripts;
    }

    private static SqlScript CreateScript(string relativeName, string fullPath, bool isSchemaScript)
    {
        var content = File.ReadAllText(fullPath, Encoding.UTF8);
        var sha256Hex = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(content)));
        return new SqlScript(relativeName, fullPath, content, sha256Hex, isSchemaScript);
    }

    public async Task MigrateAsync(string databaseDir, CancellationToken ct)
    {
        var scripts = DiscoverScripts(databaseDir);

        await using var conn = await _connectionFactory.OpenConnectionAsync(ct).ConfigureAwait(false);

        await using (var ensure = conn.CreateCommand())
        {
            ensure.CommandText = "CREATE TABLE IF NOT EXISTS schema_migration (script_name TEXT PRIMARY KEY, checksum TEXT NOT NULL, applied_at TEXT NOT NULL DEFAULT (datetime('now')));";
            await ensure.ExecuteNonQueryAsync(ct).ConfigureAwait(false);
        }

        foreach (var script in scripts)
        {
            ct.ThrowIfCancellationRequested();
            var appliedChecksum = await GetAppliedChecksumAsync(conn, script.RelativeName, ct).ConfigureAwait(false);

            if (appliedChecksum is not null)
            {
                if (string.Equals(appliedChecksum, script.Sha256Hex, StringComparison.Ordinal))
                {
#pragma warning disable CA1848
                    _logger.LogInformation("SQL script '{Script}' already applied.", script.RelativeName);
#pragma warning restore CA1848
                    continue;
                }

                if (script.IsSchemaScript)
                {
                    throw new InvalidOperationException($"Immutable schema script '{script.RelativeName}' has been modified after being applied.");
                }
            }

            await ApplyScriptAsync(conn, script, ct).ConfigureAwait(false);
        }
    }

    private static async Task<string?> GetAppliedChecksumAsync(SqliteConnection conn, string scriptName, CancellationToken ct)
    {
        await using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT checksum FROM schema_migration WHERE script_name = @name;";
        cmd.Parameters.AddWithValue("@name", scriptName);
        var result = await cmd.ExecuteScalarAsync(ct).ConfigureAwait(false);
        return result as string;
    }

    private async Task ApplyScriptAsync(SqliteConnection conn, SqlScript script, CancellationToken ct)
    {
        var tx = (SqliteTransaction)await conn.BeginTransactionAsync(ct).ConfigureAwait(false);
        try
        {
            if (!string.IsNullOrWhiteSpace(script.Content))
            {
                await using var execute = new SqliteCommand(script.Content, conn, tx);
                await execute.ExecuteNonQueryAsync(ct).ConfigureAwait(false);
            }

            await using var upsert = new SqliteCommand(
                "INSERT INTO schema_migration (script_name, checksum, applied_at) VALUES (@name, @sum, datetime('now')) ON CONFLICT (script_name) DO UPDATE SET checksum = excluded.checksum, applied_at = datetime('now');",
                conn,
                tx);
            upsert.Parameters.AddWithValue("@name", script.RelativeName);
            upsert.Parameters.AddWithValue("@sum", script.Sha256Hex);
            await upsert.ExecuteNonQueryAsync(ct).ConfigureAwait(false);

            await tx.CommitAsync(ct).ConfigureAwait(false);
#pragma warning disable CA1848
            _logger.LogInformation("Applied SQL script '{Script}'.", script.RelativeName);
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
                _logger.LogError(rollbackEx, "Failed to roll back transaction for SQL script '{Script}': {Message}", script.RelativeName, rollbackEx.Message);
#pragma warning restore CA1848
            }

#pragma warning disable CA1848
            _logger.LogError(ex, "Failed executing SQL script '{Script}': {Message}", script.RelativeName, ex.Message);
#pragma warning restore CA1848
            throw new InvalidOperationException(
                string.Format(CultureInfo.InvariantCulture, "Failed executing SQL script '{0}': {1}", script.RelativeName, ex.Message),
                ex);
        }
        finally
        {
            await tx.DisposeAsync().ConfigureAwait(false);
        }
    }
}
