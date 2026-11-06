using System;
using System.Collections.Generic;
using System.Data;
using System.Threading;
using System.Threading.Tasks;
using BorderlandsItemPoolHelper.Core;
using Microsoft.Extensions.Logging;
using Npgsql;

namespace BorderlandsItemPoolHelper.Data;

#pragma warning disable CA1848
public sealed class PgDropRepository : IDropRepository
{
    private const string SelectColumns = """
        SELECT item_id,
               item_name,
               rarity::text AS rarity,
               item_type::text AS item_type,
               manufacturer,
               enemy_id,
               enemy_name,
               enemy_kind::text AS enemy_kind,
               map_code,
               location_name,
               pool_drop_chance,
               item_drop_chance,
               verification::text AS verification
        FROM bl2.v_item_drop_chance
        """;

    private readonly NpgsqlDataSource _dataSource;
    private readonly ILogger<PgDropRepository> _logger;

    public PgDropRepository(NpgsqlDataSource dataSource, ILogger<PgDropRepository> logger)
    {
        ArgumentNullException.ThrowIfNull(dataSource);
        ArgumentNullException.ThrowIfNull(logger);
        _dataSource = dataSource;
        _logger = logger;
    }

    public Task<IReadOnlyList<DropEntry>> GetDropsForMapAsync(string mapCode, Rarity minRarity, CancellationToken ct)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(mapCode);

        var sql = SelectColumns + """

            WHERE map_code = @map_code
              AND rarity >= @min_rarity::bl2.rarity
            ORDER BY item_drop_chance DESC, item_name ASC, enemy_name ASC
            """;

        _logger.LogDebug("Querying drops for map {MapCode} with min rarity {MinRarity}", mapCode, minRarity);

        return QueryDropsAsync(sql, cmd =>
        {
            cmd.Parameters.AddWithValue("map_code", mapCode);
            cmd.Parameters.AddWithValue("min_rarity", ToPgRarity(minRarity));
        }, ct);
    }

    public Task<IReadOnlyList<DropEntry>> GetDropsForItemAsync(int itemId, CancellationToken ct)
    {
        if (itemId <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(itemId), itemId, "Item id must be greater than zero.");
        }

        var sql = SelectColumns + """

            WHERE item_id = @item_id
            ORDER BY item_drop_chance DESC, location_name ASC, enemy_name ASC
            """;

        _logger.LogDebug("Querying drops for item {ItemId}", itemId);

        return QueryDropsAsync(sql, cmd =>
        {
            cmd.Parameters.AddWithValue("item_id", itemId);
        }, ct);
    }

    public Task<IReadOnlyList<DropEntry>> SearchAsync(string? text, Rarity minRarity, CancellationToken ct)
    {
        _logger.LogDebug("Searching drops with text {Text} and min rarity {MinRarity}", text, minRarity);

        if (string.IsNullOrWhiteSpace(text))
        {
            var sql = SelectColumns + """

                WHERE rarity >= @min_rarity::bl2.rarity
                ORDER BY item_name ASC, item_drop_chance DESC
                """;

            return QueryDropsAsync(sql, cmd =>
            {
                cmd.Parameters.AddWithValue("min_rarity", ToPgRarity(minRarity));
            }, ct);
        }

        var pattern = "%" + text.Trim() + "%";
        var searchSql = SelectColumns + """

            WHERE rarity >= @min_rarity::bl2.rarity
              AND (item_name ILIKE @pattern OR enemy_name ILIKE @pattern OR location_name ILIKE @pattern)
            ORDER BY item_name ASC, item_drop_chance DESC
            """;

        return QueryDropsAsync(searchSql, cmd =>
        {
            cmd.Parameters.AddWithValue("min_rarity", ToPgRarity(minRarity));
            cmd.Parameters.AddWithValue("pattern", pattern);
        }, ct);
    }

    public Task<IReadOnlyList<DropEntry>> GetActiveHuntDropsAsync(CancellationToken ct)
    {
        var sql = """
            SELECT v.item_id,
                   v.item_name,
                   v.rarity::text AS rarity,
                   v.item_type::text AS item_type,
                   v.manufacturer,
                   v.enemy_id,
                   v.enemy_name,
                   v.enemy_kind::text AS enemy_kind,
                   v.map_code,
                   v.location_name,
                   v.pool_drop_chance,
                   v.item_drop_chance,
                   v.verification::text AS verification
            FROM bl2.v_item_drop_chance v
            JOIN bl2.hunt_target h ON h.item_id = v.item_id
            WHERE h.is_active = true
            ORDER BY v.item_name ASC, v.item_drop_chance DESC
            """;

        _logger.LogDebug("Querying active hunt target drops");

        return QueryDropsAsync(sql, _ => { }, ct);
    }

    public async Task SetHuntTargetAsync(int itemId, bool active, CancellationToken ct)
    {
        if (itemId <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(itemId), itemId, "Item id must be greater than zero.");
        }

        const string sql = """
            INSERT INTO bl2.hunt_target (item_id, is_active, added_at)
            VALUES (@item_id, @active, now())
            ON CONFLICT (item_id) DO UPDATE
            SET is_active = EXCLUDED.is_active,
                added_at = now();
            """;

        _logger.LogInformation("Setting hunt target {ItemId} active={Active}", itemId, active);

        await using var cmd = _dataSource.CreateCommand(sql);
        cmd.Parameters.AddWithValue("item_id", itemId);
        cmd.Parameters.AddWithValue("active", active);

        var affected = await cmd.ExecuteNonQueryAsync(ct).ConfigureAwait(false);
        _logger.LogDebug("Hunt target upsert affected {Affected} row(s)", affected);
    }

    private async Task<IReadOnlyList<DropEntry>> QueryDropsAsync(
        string sql,
        Action<NpgsqlCommand> configure,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(sql);
        ArgumentNullException.ThrowIfNull(configure);

        var results = new List<DropEntry>();

        await using var cmd = _dataSource.CreateCommand(sql);
        configure(cmd);

        await using var reader = await cmd.ExecuteReaderAsync(ct).ConfigureAwait(false);
        while (await reader.ReadAsync(ct).ConfigureAwait(false))
        {
            results.Add(ReadDropEntry(reader));
        }

        _logger.LogDebug("Drop query returned {Count} row(s)", results.Count);
        return results;
    }

    private static DropEntry ReadDropEntry(NpgsqlDataReader reader)
    {
        var itemId = reader.GetInt32(0);
        var itemName = reader.GetString(1);
        var rarity = ParseRarity(reader.GetString(2));
        var itemType = ParseItemType(reader.GetString(3));
        var manufacturer = reader.IsDBNull(4) ? null : reader.GetString(4);
        var enemyId = reader.GetInt32(5);
        var enemyName = reader.GetString(6);
        var enemyKind = ParseEnemyKind(reader.GetString(7));
        var mapCode = reader.GetString(8);
        var locationName = reader.GetString(9);
        var poolDropChance = reader.GetDecimal(10);
        var itemDropChance = reader.GetDecimal(11);
        var verification = ParseVerification(reader.GetString(12));

        return new DropEntry(
            itemId,
            itemName,
            rarity,
            itemType,
            manufacturer,
            enemyId,
            enemyName,
            enemyKind,
            mapCode,
            locationName,
            poolDropChance,
            itemDropChance,
            verification);
    }

    public static string ToPgRarity(Rarity rarity) => rarity switch
    {
        Rarity.Common => "common",
        Rarity.Uncommon => "uncommon",
        Rarity.Rare => "rare",
        Rarity.Epic => "epic",
        Rarity.ETech => "e_tech",
        Rarity.Unique => "unique",
        Rarity.Legendary => "legendary",
        Rarity.Seraph => "seraph",
        Rarity.Pearlescent => "pearlescent",
        Rarity.Effervescent => "effervescent",
        _ => throw new ArgumentOutOfRangeException(nameof(rarity), rarity, "Unknown rarity value.")
    };

    public static Rarity ParseRarity(string value)
    {
        ArgumentNullException.ThrowIfNull(value);

        return value switch
        {
            "common" => Rarity.Common,
            "uncommon" => Rarity.Uncommon,
            "rare" => Rarity.Rare,
            "epic" => Rarity.Epic,
            "e_tech" => Rarity.ETech,
            "unique" => Rarity.Unique,
            "legendary" => Rarity.Legendary,
            "seraph" => Rarity.Seraph,
            "pearlescent" => Rarity.Pearlescent,
            "effervescent" => Rarity.Effervescent,
            _ => throw new ArgumentOutOfRangeException(nameof(value), value, "Unknown rarity value.")
        };
    }

    public static ItemType ParseItemType(string value)
    {
        ArgumentNullException.ThrowIfNull(value);

        return value switch
        {
            "pistol" => ItemType.Pistol,
            "smg" => ItemType.Smg,
            "shotgun" => ItemType.Shotgun,
            "assault_rifle" => ItemType.AssaultRifle,
            "sniper" => ItemType.Sniper,
            "launcher" => ItemType.Launcher,
            "shield" => ItemType.Shield,
            "grenade" => ItemType.Grenade,
            "relic" => ItemType.Relic,
            "class_mod" => ItemType.ClassMod,
            _ => throw new ArgumentOutOfRangeException(nameof(value), value, "Unknown item type value.")
        };
    }

    public static EnemyKind ParseEnemyKind(string value)
    {
        ArgumentNullException.ThrowIfNull(value);

        return value switch
        {
            "story_boss" => EnemyKind.StoryBoss,
            "mini_boss" => EnemyKind.MiniBoss,
            "named" => EnemyKind.Named,
            "raid_boss" => EnemyKind.RaidBoss,
            "rare_spawn" => EnemyKind.RareSpawn,
            _ => throw new ArgumentOutOfRangeException(nameof(value), value, "Unknown enemy kind value.")
        };
    }

    public static Verification ParseVerification(string value)
    {
        ArgumentNullException.ThrowIfNull(value);

        return value switch
        {
            "unverified" => Verification.Unverified,
            "community_estimate" => Verification.CommunityEstimate,
            "verified" => Verification.Verified,
            _ => throw new ArgumentOutOfRangeException(nameof(value), value, "Unknown verification value.")
        };
    }
}
#pragma warning restore CA1848

