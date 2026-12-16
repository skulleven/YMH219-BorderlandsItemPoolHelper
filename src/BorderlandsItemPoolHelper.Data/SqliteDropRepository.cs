using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using BorderlandsItemPoolHelper.Core;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Logging;

namespace BorderlandsItemPoolHelper.Data;

public sealed class SqliteDropRepository : IDropRepository
{
    private readonly SqliteConnectionFactory _connectionFactory;
    private readonly ILogger<SqliteDropRepository> _logger;

    public SqliteDropRepository(SqliteConnectionFactory connectionFactory, ILogger<SqliteDropRepository> logger)
    {
        ArgumentNullException.ThrowIfNull(connectionFactory);
        ArgumentNullException.ThrowIfNull(logger);

        _connectionFactory = connectionFactory;
        _logger = logger;
    }

    public async Task<IReadOnlyList<DropEntry>> GetDropsForMapAsync(string mapCode, Rarity minRarity, CancellationToken ct)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(mapCode);

        const string sql = """
            SELECT item_id, item_name, rarity, item_type, manufacturer, enemy_id, enemy_name,
                   enemy_kind, map_code, location_name, pool_drop_chance, item_drop_chance, verification
            FROM v_item_drop_chance
            WHERE LOWER(map_code) = LOWER(@map_code) AND rarity_rank >= @min_rarity_rank
            ORDER BY item_drop_chance DESC, item_name ASC, enemy_name ASC;
            """;

        await using SqliteConnection connection = await _connectionFactory.OpenConnectionAsync(ct).ConfigureAwait(false);
        await using SqliteCommand command = connection.CreateCommand();
        command.CommandText = sql;
        command.Parameters.AddWithValue("@map_code", mapCode.Trim());
        command.Parameters.AddWithValue("@min_rarity_rank", ToRarityRank(minRarity));

        IReadOnlyList<DropEntry> results = await ReadDropEntriesAsync(command, ct).ConfigureAwait(false);
        LogMapQuery(results.Count, mapCode, minRarity);
        return results;
    }

    public async Task<IReadOnlyList<DropEntry>> GetDropsForItemAsync(int itemId, CancellationToken ct)
    {
        if (itemId <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(itemId), itemId, "Item id must be greater than zero.");
        }

        const string sql = """
            SELECT item_id, item_name, rarity, item_type, manufacturer, enemy_id, enemy_name,
                   enemy_kind, map_code, location_name, pool_drop_chance, item_drop_chance, verification
            FROM v_item_drop_chance
            WHERE item_id = @item_id
            ORDER BY item_drop_chance DESC, location_name ASC, enemy_name ASC;
            """;

        await using SqliteConnection connection = await _connectionFactory.OpenConnectionAsync(ct).ConfigureAwait(false);
        await using SqliteCommand command = connection.CreateCommand();
        command.CommandText = sql;
        command.Parameters.AddWithValue("@item_id", itemId);

        IReadOnlyList<DropEntry> results = await ReadDropEntriesAsync(command, ct).ConfigureAwait(false);
        LogItemQuery(results.Count, itemId);
        return results;
    }

    public async Task<IReadOnlyList<DropEntry>> SearchAsync(string? text, Rarity minRarity, CancellationToken ct)
    {
        bool hasText = !string.IsNullOrWhiteSpace(text);

        string sql = hasText
            ? """
              SELECT item_id, item_name, rarity, item_type, manufacturer, enemy_id, enemy_name,
                     enemy_kind, map_code, location_name, pool_drop_chance, item_drop_chance, verification
              FROM v_item_drop_chance
              WHERE rarity_rank >= @min_rarity_rank
                AND (LOWER(item_name) LIKE LOWER(@pattern)
                  OR LOWER(enemy_name) LIKE LOWER(@pattern)
                  OR LOWER(location_name) LIKE LOWER(@pattern))
              ORDER BY item_name ASC, item_drop_chance DESC;
              """
            : """
              SELECT item_id, item_name, rarity, item_type, manufacturer, enemy_id, enemy_name,
                     enemy_kind, map_code, location_name, pool_drop_chance, item_drop_chance, verification
              FROM v_item_drop_chance
              WHERE rarity_rank >= @min_rarity_rank
              ORDER BY item_name ASC, item_drop_chance DESC;
              """;

        await using SqliteConnection connection = await _connectionFactory.OpenConnectionAsync(ct).ConfigureAwait(false);
        await using SqliteCommand command = connection.CreateCommand();
        command.CommandText = sql;
        command.Parameters.AddWithValue("@min_rarity_rank", ToRarityRank(minRarity));
        if (hasText)
        {
            command.Parameters.AddWithValue("@pattern", "%" + text!.Trim() + "%");
        }

        IReadOnlyList<DropEntry> results = await ReadDropEntriesAsync(command, ct).ConfigureAwait(false);
        LogSearchQuery(results.Count, hasText, minRarity);
        return results;
    }

    public async Task<IReadOnlyList<DropEntry>> SearchFilteredAsync(DropSearchFilter filter, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(filter);

        List<string> conditions = [];
        bool hasItem = !string.IsNullOrWhiteSpace(filter.ItemName);
        bool hasLocation = !string.IsNullOrWhiteSpace(filter.LocationName);
        bool hasCampaign = !string.IsNullOrWhiteSpace(filter.CampaignCode);

        conditions.Add(filter.ExactRarity.HasValue
            ? "rarity_rank = @exact_rarity_rank"
            : "rarity_rank >= @min_rarity_rank");

        if (hasItem)
        {
            conditions.Add("LOWER(item_name) LIKE LOWER(@item_pattern)");
        }

        if (hasLocation)
        {
            conditions.Add("(LOWER(location_name) LIKE LOWER(@location_pattern) OR LOWER(map_code) LIKE LOWER(@location_pattern))");
        }

        if (hasCampaign)
        {
            conditions.Add("UPPER(campaign_code) = UPPER(@campaign_code)");
        }

        string sql =
            "SELECT item_id, item_name, rarity, item_type, manufacturer, enemy_id, enemy_name, " +
            "enemy_kind, map_code, location_name, pool_drop_chance, item_drop_chance, verification " +
            "FROM v_item_drop_chance WHERE " +
            string.Join(" AND ", conditions) +
            " ORDER BY item_name ASC, item_drop_chance DESC;";

        await using SqliteConnection connection = await _connectionFactory.OpenConnectionAsync(ct).ConfigureAwait(false);
        await using SqliteCommand command = connection.CreateCommand();
        command.CommandText = sql;

        if (filter.ExactRarity.HasValue)
        {
            command.Parameters.AddWithValue("@exact_rarity_rank", ToRarityRank(filter.ExactRarity.Value));
        }
        else
        {
            command.Parameters.AddWithValue("@min_rarity_rank", ToRarityRank(filter.MinRarity));
        }

        if (hasItem)
        {
            command.Parameters.AddWithValue("@item_pattern", "%" + filter.ItemName!.Trim() + "%");
        }

        if (hasLocation)
        {
            command.Parameters.AddWithValue("@location_pattern", "%" + filter.LocationName!.Trim() + "%");
        }

        if (hasCampaign)
        {
            command.Parameters.AddWithValue("@campaign_code", filter.CampaignCode!.Trim());
        }

        IReadOnlyList<DropEntry> results = await ReadDropEntriesAsync(command, ct).ConfigureAwait(false);
        LogSearchQuery(results.Count, hasItem || hasLocation || hasCampaign, filter.ExactRarity ?? filter.MinRarity);
        return results;
    }

    public async Task<IReadOnlyList<CampaignInfo>> GetCampaignsAsync(CancellationToken ct)
    {
        const string sql = "SELECT code, display_name FROM campaign ORDER BY campaign_id ASC;";

        await using SqliteConnection connection = await _connectionFactory.OpenConnectionAsync(ct).ConfigureAwait(false);
        await using SqliteCommand command = connection.CreateCommand();
        command.CommandText = sql;

        List<CampaignInfo> results = [];
        await using SqliteDataReader reader = await command.ExecuteReaderAsync(ct).ConfigureAwait(false);
        while (await reader.ReadAsync(ct).ConfigureAwait(false))
        {
            results.Add(new CampaignInfo(reader.GetString(0), reader.GetString(1)));
        }

        return results;
    }

    public async Task<IReadOnlyList<DropEntry>> GetActiveHuntDropsAsync(CancellationToken ct)
    {
        const string sql = """
            SELECT v.item_id, v.item_name, v.rarity, v.item_type, v.manufacturer, v.enemy_id, v.enemy_name,
                   v.enemy_kind, v.map_code, v.location_name, v.pool_drop_chance, v.item_drop_chance, v.verification
            FROM v_item_drop_chance v
            JOIN hunt_target h ON h.item_id = v.item_id AND h.enemy_id = v.enemy_id
            WHERE h.is_active = 1
            ORDER BY v.item_name ASC, v.item_drop_chance DESC;
            """;

        await using SqliteConnection connection = await _connectionFactory.OpenConnectionAsync(ct).ConfigureAwait(false);
        await using SqliteCommand command = connection.CreateCommand();
        command.CommandText = sql;

        IReadOnlyList<DropEntry> results = await ReadDropEntriesAsync(command, ct).ConfigureAwait(false);
        LogHuntQuery(results.Count);
        return results;
    }

    public async Task SetHuntTargetAsync(int itemId, int enemyId, bool active, CancellationToken ct)
    {
        if (itemId <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(itemId), itemId, "Item id must be greater than zero.");
        }

        if (enemyId <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(enemyId), enemyId, "Enemy id must be greater than zero.");
        }

        const string sql = """
            INSERT INTO hunt_target (item_id, enemy_id, is_active, added_at)
            VALUES (@item_id, @enemy_id, @active, datetime('now'))
            ON CONFLICT (item_id, enemy_id) DO UPDATE
            SET is_active = excluded.is_active,
                added_at = datetime('now');
            """;

        await using SqliteConnection connection = await _connectionFactory.OpenConnectionAsync(ct).ConfigureAwait(false);
        await using SqliteCommand command = connection.CreateCommand();
        command.CommandText = sql;
        command.Parameters.AddWithValue("@item_id", itemId);
        command.Parameters.AddWithValue("@enemy_id", enemyId);
        command.Parameters.AddWithValue("@active", active ? 1 : 0);

        int affected = await command.ExecuteNonQueryAsync(ct).ConfigureAwait(false);
        LogHuntUpsert(affected, itemId, enemyId, active);
    }

    private static async Task<IReadOnlyList<DropEntry>> ReadDropEntriesAsync(SqliteCommand command, CancellationToken ct)
    {
        List<DropEntry> results = [];
        await using SqliteDataReader reader = await command.ExecuteReaderAsync(ct).ConfigureAwait(false);
        while (await reader.ReadAsync(ct).ConfigureAwait(false))
        {
            results.Add(ReadDropEntry(reader));
        }

        return results;
    }

    internal static DropEntry ReadDropEntry(SqliteDataReader reader)
    {
        ArgumentNullException.ThrowIfNull(reader);

        decimal poolDropChance = Math.Round(reader.GetDecimal(10), 6);
        decimal itemDropChance = Math.Round(reader.GetDecimal(11), 6);

        return new DropEntry(
            ItemId: reader.GetInt32(0),
            ItemName: reader.GetString(1),
            Rarity: ParseRarity(reader.GetString(2)),
            ItemType: ParseItemType(reader.GetString(3)),
            Manufacturer: reader.IsDBNull(4) ? null : reader.GetString(4),
            EnemyId: reader.GetInt32(5),
            EnemyName: reader.GetString(6),
            EnemyKind: ParseEnemyKind(reader.GetString(7)),
            MapCode: reader.GetString(8),
            LocationName: reader.GetString(9),
            PoolDropChance: poolDropChance,
            ItemDropChance: itemDropChance,
            Verification: ParseVerification(reader.GetString(12)));
    }

    public static int ToRarityRank(Rarity rarity) => rarity switch
    {
        Rarity.Common => 0,
        Rarity.Uncommon => 1,
        Rarity.Rare => 2,
        Rarity.Epic => 3,
        Rarity.ETech => 4,
        Rarity.Unique => 5,
        Rarity.Legendary => 6,
        Rarity.Seraph => 7,
        Rarity.Pearlescent => 8,
        Rarity.Effervescent => 9,
        _ => throw new ArgumentOutOfRangeException(nameof(rarity), rarity, "Unknown rarity value."),
    };

    public static string ToDbRarity(Rarity rarity) => rarity switch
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
        _ => throw new ArgumentOutOfRangeException(nameof(rarity), rarity, "Unknown rarity value."),
    };

    public static Rarity ParseRarity(string value)
    {
        ArgumentNullException.ThrowIfNull(value);
        return Normalize(value) switch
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
            _ => throw new ArgumentOutOfRangeException(nameof(value), value, "Unknown rarity value."),
        };
    }

    public static ItemType ParseItemType(string value)
    {
        ArgumentNullException.ThrowIfNull(value);
        return Normalize(value) switch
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
            _ => throw new ArgumentOutOfRangeException(nameof(value), value, "Unknown item type value."),
        };
    }

    public static EnemyKind ParseEnemyKind(string value)
    {
        ArgumentNullException.ThrowIfNull(value);
        return Normalize(value) switch
        {
            "story_boss" => EnemyKind.StoryBoss,
            "mini_boss" => EnemyKind.MiniBoss,
            "named" => EnemyKind.Named,
            "raid_boss" => EnemyKind.RaidBoss,
            "rare_spawn" => EnemyKind.RareSpawn,
            _ => throw new ArgumentOutOfRangeException(nameof(value), value, "Unknown enemy kind value."),
        };
    }

    public static Verification ParseVerification(string value)
    {
        ArgumentNullException.ThrowIfNull(value);
        return Normalize(value) switch
        {
            "unverified" => Verification.Unverified,
            "community_estimate" => Verification.CommunityEstimate,
            "verified" => Verification.Verified,
            _ => throw new ArgumentOutOfRangeException(nameof(value), value, "Unknown verification value."),
        };
    }

    private static string Normalize(string value) => value.Trim().ToLowerInvariant();

#pragma warning disable CA1848
    private void LogMapQuery(int count, string mapCode, Rarity minRarity) =>
        _logger.LogDebug("Map drop query returned {Count} rows for map {MapCode} (min rarity {MinRarity}).", count, mapCode, minRarity);

    private void LogItemQuery(int count, int itemId) =>
        _logger.LogDebug("Item drop query returned {Count} rows for item {ItemId}.", count, itemId);

    private void LogSearchQuery(int count, bool hasText, Rarity minRarity) =>
        _logger.LogDebug("Search drop query returned {Count} rows (text filter: {HasText}, min rarity {MinRarity}).", count, hasText, minRarity);

    private void LogHuntQuery(int count) =>
        _logger.LogDebug("Active hunt drop query returned {Count} rows.", count);

    private void LogHuntUpsert(int affected, int itemId, int enemyId, bool active) =>
        _logger.LogInformation("Hunt target for item {ItemId} (enemy {EnemyId}) set to active={Active} ({Affected} rows affected).", itemId, enemyId, active, affected);
#pragma warning restore CA1848
}

