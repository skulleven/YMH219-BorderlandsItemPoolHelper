using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using BorderlandsItemPoolHelper.Core;
using BorderlandsItemPoolHelper.Data;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Logging.Abstractions;

namespace BorderlandsItemPoolHelper.Data.Tests;

public sealed class SearchFilterTests : IAsyncLifetime
{
    private readonly string _dbPath;
    private readonly SqliteConnectionFactory _connectionFactory;
    private readonly SqliteDropRepository _repository;

    public SearchFilterTests()
    {
        _dbPath = Path.Combine(Path.GetTempPath(), $"bl2_search_test_{Guid.NewGuid():N}.db");
        _connectionFactory = new SqliteConnectionFactory($"Data Source={_dbPath}");
        _repository = new SqliteDropRepository(_connectionFactory, NullLogger<SqliteDropRepository>.Instance);
    }

    public async Task InitializeAsync()
    {
        string databaseDir = LocateDatabaseDirectory();
        var migrator = new SqlMigrator(_connectionFactory, NullLogger<SqlMigrator>.Instance);
        await migrator.MigrateAsync(databaseDir, CancellationToken.None).ConfigureAwait(false);
    }

    public Task DisposeAsync()
    {
        SqliteConnection.ClearAllPools();
        if (File.Exists(_dbPath))
        {
            try
            {
                File.Delete(_dbPath);
            }
            catch (IOException)
            {
            }
        }

        return Task.CompletedTask;
    }

    private static string LocateDatabaseDirectory()
    {
        DirectoryInfo? current = new DirectoryInfo(AppContext.BaseDirectory);
        while (current is not null)
        {
            string candidate = Path.Combine(current.FullName, "database");
            if (File.Exists(Path.Combine(candidate, "001_schema.sql")))
            {
                return candidate;
            }

            current = current.Parent;
        }

        throw new DirectoryNotFoundException("Could not locate repository 'database' directory.");
    }

    [Fact]
    public async Task GetCampaignsAsync_ReturnsAllSevenSeededCampaigns()
    {
        IReadOnlyList<CampaignInfo> campaigns = await _repository.GetCampaignsAsync(CancellationToken.None);

        Assert.Equal(7, campaigns.Count);
        string[] codes = campaigns.Select(c => c.Code).OrderBy(c => c, StringComparer.Ordinal).ToArray();
        Assert.Equal(["BASE", "HAMMERLOCK", "HEADHUNTER", "LILITH", "SCARLETT", "TINA", "TORGUE"], codes);
    }

    [Fact]
    public async Task SearchFilteredAsync_EmptyFilter_ReturnsAllDrops()
    {
        IReadOnlyList<DropEntry> results = await _repository.SearchFilteredAsync(new DropSearchFilter(), CancellationToken.None);

        Assert.True(results.Count > 200, $"Expected more than 200 drops, got {results.Count}.");
    }

    [Fact]
    public async Task SearchFilteredAsync_ItemNameOnly_MatchesCaseInsensitivePartial()
    {
        IReadOnlyList<DropEntry> results = await _repository.SearchFilteredAsync(
            new DropSearchFilter(ItemName: "harold"),
            CancellationToken.None);

        Assert.NotEmpty(results);
        Assert.Contains(results, r => string.Equals(r.ItemName, "Unkempt Harold", StringComparison.Ordinal));
    }

    [Fact]
    public async Task SearchFilteredAsync_LocationNameOnly_MatchesDisplayNameAndMapCode()
    {
        IReadOnlyList<DropEntry> byDisplayName = await _repository.SearchFilteredAsync(
            new DropSearchFilter(LocationName: "Three Horns"),
            CancellationToken.None);

        Assert.NotEmpty(byDisplayName);
        Assert.All(byDisplayName, r => Assert.Contains("Three Horns", r.LocationName, StringComparison.OrdinalIgnoreCase));

        IReadOnlyList<DropEntry> byMapCode = await _repository.SearchFilteredAsync(
            new DropSearchFilter(LocationName: "Grass_Lynchwood_P"),
            CancellationToken.None);

        Assert.NotEmpty(byMapCode);
        Assert.All(byMapCode, r => Assert.Equal("Grass_Lynchwood_P", r.MapCode));
    }

    [Fact]
    public async Task SearchFilteredAsync_ExactRarityOnly_ReturnsOnlyMatchingRarity()
    {
        IReadOnlyList<DropEntry> seraph = await _repository.SearchFilteredAsync(
            new DropSearchFilter(ExactRarity: Rarity.Seraph),
            CancellationToken.None);

        Assert.NotEmpty(seraph);
        Assert.All(seraph, r => Assert.Equal(Rarity.Seraph, r.Rarity));

        IReadOnlyList<DropEntry> effervescent = await _repository.SearchFilteredAsync(
            new DropSearchFilter(ExactRarity: Rarity.Effervescent),
            CancellationToken.None);

        Assert.NotEmpty(effervescent);
        Assert.All(effervescent, r => Assert.Equal(Rarity.Effervescent, r.Rarity));
    }

    [Fact]
    public async Task SearchFilteredAsync_DlcOnly_ReturnsOnlyMatchingCampaign()
    {
        IReadOnlyList<DropEntry> tina = await _repository.SearchFilteredAsync(
            new DropSearchFilter(CampaignCode: "TINA"),
            CancellationToken.None);

        Assert.NotEmpty(tina);
        Assert.Contains(tina, r => r.ItemName is "Magic Missile" or "Ogre" or "Chain Lightning");
        Assert.DoesNotContain(tina, r => string.Equals(r.ItemName, "Unkempt Harold", StringComparison.Ordinal));
    }

    [Fact]
    public async Task SearchFilteredAsync_CombinedAllFourFilters_NarrowsResultsAccurately()
    {
        IReadOnlyList<DropEntry> matched = await _repository.SearchFilteredAsync(
            new DropSearchFilter(
                ItemName: "harold",
                LocationName: "Three Horns",
                ExactRarity: Rarity.Legendary,
                CampaignCode: "BASE"),
            CancellationToken.None);

        DropEntry single = Assert.Single(matched);
        Assert.Equal("Unkempt Harold", single.ItemName);
        Assert.Equal(Rarity.Legendary, single.Rarity);
        Assert.Contains("Three Horns - Divide", single.LocationName, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("Savage Lee", single.EnemyName, StringComparison.OrdinalIgnoreCase);

        IReadOnlyList<DropEntry> mismatched = await _repository.SearchFilteredAsync(
            new DropSearchFilter(ItemName: "harold", CampaignCode: "TINA"),
            CancellationToken.None);

        Assert.Empty(mismatched);
    }

    [Theory]
    [InlineData("grass_lynchwood_p")]
    [InlineData("GRASS_LYNCHWOOD_P")]
    [InlineData("Grass_Lynchwood_P")]
    public async Task GetDropsForMapAsync_MatchesMapCodeCaseInsensitively(string mapCode)
    {
        IReadOnlyList<DropEntry> drops = await _repository.GetDropsForMapAsync(
            mapCode,
            Rarity.Legendary,
            CancellationToken.None);

        Assert.NotEmpty(drops);
        Assert.All(drops, drop =>
        {
            Assert.True(
                drop.Rarity >= Rarity.Legendary,
                $"Expected Legendary+ rarity but got {drop.Rarity} for item '{drop.ItemName}'.");
            Assert.Equal("Grass_Lynchwood_P", drop.MapCode);
        });
    }
}

