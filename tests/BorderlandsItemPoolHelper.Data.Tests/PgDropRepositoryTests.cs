using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using BorderlandsItemPoolHelper.Core;
using BorderlandsItemPoolHelper.Data;
using Microsoft.Extensions.Logging.Abstractions;
using Npgsql;
using Xunit;

namespace BorderlandsItemPoolHelper.Data.Tests;

public sealed class PgDropRepositoryTests
{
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
    public void ToPgRarity_ThenParseRarity_RoundTrips(Rarity rarity)
    {
        var pg = PgDropRepository.ToPgRarity(rarity);
        Assert.False(string.IsNullOrWhiteSpace(pg));
        var parsed = PgDropRepository.ParseRarity(pg);
        Assert.Equal(rarity, parsed);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("not_a_rarity")]
    [InlineData("legendary_typo")]
    public void ParseRarity_UnknownValue_Throws(string value)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => PgDropRepository.ParseRarity(value));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("not_an_item_type")]
    [InlineData("gun_typo")]
    public void ParseItemType_UnknownValue_Throws(string value)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => PgDropRepository.ParseItemType(value));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("not_an_enemy_kind")]
    [InlineData("boss_typo")]
    public void ParseEnemyKind_UnknownValue_Throws(string value)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => PgDropRepository.ParseEnemyKind(value));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("not_a_verification")]
    [InlineData("verified_typo")]
    public void ParseVerification_UnknownValue_Throws(string value)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => PgDropRepository.ParseVerification(value));
    }

    [Fact]
    public void Constructor_NullDataSource_Throws()
    {
        Assert.Throws<ArgumentNullException>(() =>
            new PgDropRepository(null!, NullLogger<PgDropRepository>.Instance));
    }

    [Fact]
    public void Constructor_NullLogger_Throws()
    {
        using var ds = CreateDataSource();
        Assert.Throws<ArgumentNullException>(() => new PgDropRepository(ds, null!));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public async Task GetDropsForMapAsync_NullOrBlankMapCode_Throws(string? mapCode)
    {
        using var ds = CreateDataSource();
        var repo = new PgDropRepository(ds, NullLogger<PgDropRepository>.Instance);
        await Assert.ThrowsAnyAsync<ArgumentException>(() =>
            repo.GetDropsForMapAsync(mapCode!, Rarity.Common, CancellationToken.None));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(int.MinValue)]
    public async Task GetDropsForItemAsync_NonPositiveItemId_Throws(int itemId)
    {
        using var ds = CreateDataSource();
        var repo = new PgDropRepository(ds, NullLogger<PgDropRepository>.Instance);
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() =>
            repo.GetDropsForItemAsync(itemId, CancellationToken.None));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(int.MinValue)]
    public async Task SetHuntTargetAsync_NonPositiveItemId_Throws(int itemId)
    {
        using var ds = CreateDataSource();
        var repo = new PgDropRepository(ds, NullLogger<PgDropRepository>.Instance);
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() =>
            repo.SetHuntTargetAsync(itemId, true, CancellationToken.None));
    }

    [Fact]
    public void DiscoverScripts_FindsRealRepoScripts()
    {
        var dir = PgTestDatabase.LocateDatabaseDir();
        var scripts = SqlMigrator.DiscoverScripts(dir).ToList();

        Assert.Equal(50, scripts.Count);
        Assert.Contains(scripts, s => s.RelativeName.Contains("001_schema.sql", StringComparison.Ordinal));
        Assert.Contains(scripts, s => s.RelativeName.Contains("002_functions.sql", StringComparison.Ordinal));
        Assert.Contains(scripts, s => s.RelativeName.Contains("010_items.sql", StringComparison.Ordinal));
        Assert.Contains(scripts, s => s.RelativeName.Contains("011_items_dlc.sql", StringComparison.Ordinal));
        Assert.Contains(scripts, s => s.RelativeName.Contains("012_items_extended.sql", StringComparison.Ordinal));
        Assert.Contains(scripts, s => s.RelativeName.Contains("020_locations.sql", StringComparison.Ordinal));
        Assert.Contains(scripts, s => s.RelativeName.Contains("021_locations_dlc.sql", StringComparison.Ordinal));
        Assert.Contains(scripts, s => s.RelativeName.Contains("022_locations_extended.sql", StringComparison.Ordinal));
        Assert.Equal(31, scripts.Count(s => s.RelativeName.Contains("pools/1", StringComparison.Ordinal)));
        Assert.Equal(11, scripts.Count(s => s.RelativeName.Contains("pools/2", StringComparison.Ordinal)));
    }

    [Fact]
    public async Task DatabaseIntegration_MigratesAndExecutesSeededPools_WhenEnvConfigured()
    {
        var env = Environment.GetEnvironmentVariable(PgTestDatabase.EnvVarName);
        if (string.IsNullOrWhiteSpace(env))
        {
            return;
        }

        await VerifyAgainstLivePostgresAsync();
    }

    internal static async Task VerifyAgainstLivePostgresAsync()
    {
        var db = new PgTestDatabase();
        await db.InitializeAsync();
        try
        {
            var repo = new PgDropRepository(db.DataSource, NullLogger<PgDropRepository>.Instance);

            var bossCliffs = await repo.GetDropsForMapAsync("Boss_Cliffs_P", Rarity.Legendary, CancellationToken.None);
            Assert.Equal(2, bossCliffs.Count);
            Assert.Contains(bossCliffs, d => d.ItemName == "Bitch");
            Assert.Contains(bossCliffs, d => d.ItemName == "The Sham");
            Assert.All(bossCliffs, d => Assert.Equal(0.05m, d.ItemDropChance));

            var glacial = await repo.GetDropsForMapAsync("Glacial_P", Rarity.Legendary, CancellationToken.None);
            var hornet = Assert.Single(glacial);
            Assert.Equal("Hornet", hornet.ItemName);
            Assert.Equal("Knuckle Dragger", hornet.EnemyName);
            Assert.Equal(0.10m, hornet.ItemDropChance);

            var coveLegendary = await repo.GetDropsForMapAsync("Cove_P", Rarity.Legendary, CancellationToken.None);
            Assert.Empty(coveLegendary);

            var coveUnique = await repo.GetDropsForMapAsync("Cove_P", Rarity.Unique, CancellationToken.None);
            Assert.Contains(coveUnique, d => d.Rarity == Rarity.Unique && d.ItemName == "KerBlaster");

            var unknown = await repo.GetDropsForMapAsync("No_Such_Map_P", Rarity.Common, CancellationToken.None);
            Assert.Empty(unknown);

            await repo.SetHuntTargetAsync(hornet.ItemId, true, CancellationToken.None);
            var activeAfter = await repo.GetActiveHuntDropsAsync(CancellationToken.None);
            Assert.Contains(activeAfter, d => d.ItemId == hornet.ItemId);

            await repo.SetHuntTargetAsync(hornet.ItemId, false, CancellationToken.None);
            var activeFinal = await repo.GetActiveHuntDropsAsync(CancellationToken.None);
            Assert.DoesNotContain(activeFinal, d => d.ItemId == hornet.ItemId);
        }
        finally
        {
            await db.DisposeAsync();
        }
    }

    private static NpgsqlDataSource CreateDataSource()
    {
        var builder = new NpgsqlDataSourceBuilder("Host=localhost;Database=bl2_test_placeholder;Username=postgres");
        return builder.Build();
    }
}
