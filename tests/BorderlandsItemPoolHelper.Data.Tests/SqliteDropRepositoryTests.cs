using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using BorderlandsItemPoolHelper.Core;
using BorderlandsItemPoolHelper.Data;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace BorderlandsItemPoolHelper.Data.Tests;

public sealed class SqliteDropRepositoryTests
{
    private static ILogger<SqliteDropRepository> NullRepoLogger => NullLogger<SqliteDropRepository>.Instance;

    [Theory]
    [InlineData(Rarity.Common)]
    [InlineData(Rarity.Uncommon)]
    [InlineData(Rarity.Rare)]
    [InlineData(Rarity.Epic)]
    [InlineData(Rarity.ETech)]
    [InlineData(Rarity.Unique)]
    [InlineData(Rarity.Legendary)]
    [InlineData(Rarity.Seraph)]
    [InlineData(Rarity.Pearlescent)]
    [InlineData(Rarity.Effervescent)]
    public void ToDbRarity_ThenParseRarity_RoundTrips(Rarity rarity)
    {
        var dbValue = SqliteDropRepository.ToDbRarity(rarity);
        var parsed = SqliteDropRepository.ParseRarity(dbValue);
        Assert.Equal(rarity, parsed);
    }

    [Fact]
    public void ToRarityRank_MatchesEnumOrder()
    {
        Assert.Equal(0, SqliteDropRepository.ToRarityRank(Rarity.Common));
        Assert.Equal(1, SqliteDropRepository.ToRarityRank(Rarity.Uncommon));
        Assert.Equal(2, SqliteDropRepository.ToRarityRank(Rarity.Rare));
        Assert.Equal(3, SqliteDropRepository.ToRarityRank(Rarity.Epic));
        Assert.Equal(4, SqliteDropRepository.ToRarityRank(Rarity.ETech));
        Assert.Equal(5, SqliteDropRepository.ToRarityRank(Rarity.Unique));
        Assert.Equal(6, SqliteDropRepository.ToRarityRank(Rarity.Legendary));
        Assert.Equal(7, SqliteDropRepository.ToRarityRank(Rarity.Seraph));
        Assert.Equal(8, SqliteDropRepository.ToRarityRank(Rarity.Pearlescent));
        Assert.Equal(9, SqliteDropRepository.ToRarityRank(Rarity.Effervescent));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("not_a_rarity")]
    [InlineData("legendary_typo")]
    public void ParseRarity_UnknownValue_Throws(string value)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => SqliteDropRepository.ParseRarity(value));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("not_an_item_type")]
    [InlineData("weapon_typo")]
    public void ParseItemType_UnknownValue_Throws(string value)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => SqliteDropRepository.ParseItemType(value));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("not_an_enemy_kind")]
    [InlineData("boss_typo")]
    public void ParseEnemyKind_UnknownValue_Throws(string value)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => SqliteDropRepository.ParseEnemyKind(value));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("not_a_verification")]
    [InlineData("verified_typo")]
    public void ParseVerification_UnknownValue_Throws(string value)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => SqliteDropRepository.ParseVerification(value));
    }

    [Fact]
    public void Constructor_NullConnectionFactory_Throws()
    {
        Assert.Throws<ArgumentNullException>(() =>
            new SqliteDropRepository(null!, NullRepoLogger));
    }

    [Fact]
    public void Constructor_NullLogger_Throws()
    {
        var factory = new SqliteConnectionFactory("Data Source=:memory:");
        Assert.Throws<ArgumentNullException>(() =>
            new SqliteDropRepository(factory, null!));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public async Task GetDropsForMapAsync_NullOrBlankMapCode_Throws(string? mapCode)
    {
        var factory = new SqliteConnectionFactory("Data Source=:memory:");
        var repo = new SqliteDropRepository(factory, NullRepoLogger);
        await Assert.ThrowsAnyAsync<ArgumentException>(() =>
            repo.GetDropsForMapAsync(mapCode!, Rarity.Legendary, CancellationToken.None));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(int.MinValue)]
    public async Task GetDropsForItemAsync_NonPositiveItemId_Throws(int itemId)
    {
        var factory = new SqliteConnectionFactory("Data Source=:memory:");
        var repo = new SqliteDropRepository(factory, NullRepoLogger);
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() =>
            repo.GetDropsForItemAsync(itemId, CancellationToken.None));
    }

    [Theory]
    [InlineData(0, 1)]
    [InlineData(-1, 1)]
    [InlineData(1, 0)]
    [InlineData(1, -1)]
    public async Task SetHuntTargetAsync_NonPositiveIds_Throws(int itemId, int enemyId)
    {
        var factory = new SqliteConnectionFactory("Data Source=:memory:");
        var repo = new SqliteDropRepository(factory, NullRepoLogger);
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() =>
            repo.SetHuntTargetAsync(itemId, enemyId, true, CancellationToken.None));
    }

    [Fact]
    public void DiscoverScripts_FindsRealRepoScripts()
    {
        var databaseDir = SqliteTestDatabase.LocateDatabaseDir();
        var scripts = SqlMigrator.DiscoverScripts(databaseDir).ToList();

        Assert.Equal(51, scripts.Count);

        var names = new HashSet<string>(scripts.Select(s => s.RelativeName), StringComparer.Ordinal);
        Assert.Contains("001_schema.sql", names);
        Assert.Contains("002_functions.sql", names);
        Assert.Contains("003_hunt_target_enemy.sql", names);
        Assert.Contains("010_items.sql", names);
        Assert.Contains("011_items_dlc.sql", names);
        Assert.Contains("012_items_extended.sql", names);
        Assert.Contains("020_locations.sql", names);
        Assert.Contains("021_locations_dlc.sql", names);
        Assert.Contains("022_locations_extended.sql", names);

        Assert.Equal(31, scripts.Count(s => s.RelativeName.Contains("pools/1", StringComparison.Ordinal)));
        Assert.Equal(11, scripts.Count(s => s.RelativeName.Contains("pools/2", StringComparison.Ordinal)));
    }

    [Fact]
    public async Task DatabaseIntegration_MigratesAndQueriesSeededPools()
    {
        var db = new SqliteTestDatabase();
        await db.InitializeAsync();
        try
        {
            var repo = new SqliteDropRepository(db.ConnectionFactory, NullRepoLogger);
            await RunSeedAssertionsAsync(repo);
        }
        finally
        {
            await db.DisposeAsync();
        }
    }

    private static async Task RunSeedAssertionsAsync(SqliteDropRepository repo)
    {
        var bossCliffs = await repo.GetDropsForMapAsync("Boss_Cliffs_P", Rarity.Legendary, CancellationToken.None);
        Assert.Equal(2, bossCliffs.Count);
        Assert.Contains(bossCliffs, d => d.ItemName == "Bitch");
        Assert.Contains(bossCliffs, d => d.ItemName == "The Sham");
        Assert.All(bossCliffs, d => Assert.Equal(0.05m, d.ItemDropChance));

        var glacial = await repo.GetDropsForMapAsync("Glacial_P", Rarity.Legendary, CancellationToken.None);
        var glacialRow = Assert.Single(glacial);
        Assert.Equal("Hornet", glacialRow.ItemName);
        Assert.Equal("Knuckle Dragger", glacialRow.EnemyName);
        Assert.Equal(0.10m, glacialRow.ItemDropChance);

        var coveLegendary = await repo.GetDropsForMapAsync("Cove_P", Rarity.Legendary, CancellationToken.None);
        Assert.Empty(coveLegendary);

        var coveUnique = await repo.GetDropsForMapAsync("Cove_P", Rarity.Unique, CancellationToken.None);
        var kerBlaster = Assert.Single(coveUnique, d => d.ItemName == "KerBlaster");
        Assert.Equal(Rarity.Unique, kerBlaster.Rarity);

        var testingZone = await repo.GetDropsForMapAsync("TestingZone_P", Rarity.Pearlescent, CancellationToken.None);
        Assert.NotEmpty(testingZone);
        Assert.Contains(testingZone, d => d.ItemName == "Butcher");

        var easter = await repo.GetDropsForMapAsync("Easter_P", Rarity.Legendary, CancellationToken.None);
        Assert.NotEmpty(easter);
        Assert.Contains(easter, d => d.ItemName == "Norfleet");

        var missing = await repo.GetDropsForMapAsync("No_Such_Map_P", Rarity.Common, CancellationToken.None);
        Assert.Empty(missing);

        var search = await repo.SearchAsync("hornet", Rarity.Legendary, CancellationToken.None);
        Assert.Contains(search, r => r.ItemName == "Hornet");
        var hornet = search.First(r => r.ItemName == "Hornet");

        var byItem = await repo.GetDropsForItemAsync(hornet.ItemId, CancellationToken.None);
        Assert.NotEmpty(byItem);
        Assert.All(byItem, r => Assert.Equal(hornet.ItemId, r.ItemId));

        await repo.SetHuntTargetAsync(glacialRow.ItemId, glacialRow.EnemyId, true, CancellationToken.None);
        var activeAfterEnable = await repo.GetActiveHuntDropsAsync(CancellationToken.None);
        var onlyHunted = Assert.Single(activeAfterEnable);
        Assert.Equal(glacialRow.ItemId, onlyHunted.ItemId);
        Assert.Equal(glacialRow.EnemyId, onlyHunted.EnemyId);
        Assert.Equal("Knuckle Dragger", onlyHunted.EnemyName);

        await repo.SetHuntTargetAsync(glacialRow.ItemId, glacialRow.EnemyId, false, CancellationToken.None);
        var activeAfterDisable = await repo.GetActiveHuntDropsAsync(CancellationToken.None);
        Assert.Empty(activeAfterDisable);
    }
}

