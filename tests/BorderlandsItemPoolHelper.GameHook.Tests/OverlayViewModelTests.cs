using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using BorderlandsItemPoolHelper.App.Overlay;
using BorderlandsItemPoolHelper.Core;
using Xunit;

namespace BorderlandsItemPoolHelper.GameHook.Tests;

public sealed class OverlayViewModelTests
{
    [Fact]
    public async Task RefreshForMapAsync_FiltersByMinRarity()
    {
        var repo = new FakeDropRepository
        {
            MapDrops =
            [
                CreateEntry(1, "Legendary A", Rarity.Legendary, 0.10m),
                CreateEntry(2, "Pearlescent B", Rarity.Pearlescent, 0.05m),
                CreateEntry(3, "Seraph C", Rarity.Seraph, 0.02m),
                CreateEntry(4, "Unique D", Rarity.Unique, 0.20m),
                CreateEntry(5, "Rare E", Rarity.Rare, 0.30m),
            ],
        };
        var vm = new OverlayViewModel(repo) { MinRarity = Rarity.Legendary };

        await vm.RefreshForMapAsync("MAP1", CancellationToken.None);

        Assert.Equal(3, vm.Rows.Count);
        Assert.DoesNotContain(vm.Rows, r => r.ItemId == 4);
        Assert.DoesNotContain(vm.Rows, r => r.ItemId == 5);
        Assert.Contains(vm.Rows, r => r.ItemId == 1);
        Assert.Contains(vm.Rows, r => r.ItemId == 2);
        Assert.Contains(vm.Rows, r => r.ItemId == 3);
    }

    [Fact]
    public async Task RefreshForMapAsync_SortsByChanceDescending_AndMarksHuntTargets()
    {
        var repo = new FakeDropRepository
        {
            MapDrops =
            [
                CreateEntry(1, "Low", Rarity.Legendary, 0.01m),
                CreateEntry(2, "High", Rarity.Legendary, 0.40m),
                CreateEntry(3, "Mid", Rarity.Legendary, 0.10m),
            ],
            HuntDrops =
            [
                CreateEntry(2, "High", Rarity.Legendary, 0.40m),
            ],
        };
        var vm = new OverlayViewModel(repo) { MinRarity = Rarity.Legendary };

        await vm.RefreshForMapAsync("MAP1", CancellationToken.None);

        int[] expectedOrder = [2, 3, 1];
        Assert.Equal(expectedOrder, vm.Rows.Select(r => r.ItemId).ToArray());
        Assert.True(vm.Rows.Single(r => r.ItemId == 2).IsHuntTarget);
        Assert.False(vm.Rows.Single(r => r.ItemId == 1).IsHuntTarget);
        Assert.False(vm.Rows.Single(r => r.ItemId == 3).IsHuntTarget);
    }

    [Fact]
    public async Task RefreshForMapAsync_FormatsUnverifiedWithSuffix()
    {
        var repo = new FakeDropRepository
        {
            MapDrops =
            [
                CreateEntry(1, "Unverified", Rarity.Legendary, 0.05m, Verification.Unverified),
                CreateEntry(2, "Verified", Rarity.Legendary, 0.10m, Verification.Verified),
                CreateEntry(3, "Estimate", Rarity.Legendary, 0.20m, Verification.CommunityEstimate),
            ],
        };
        var vm = new OverlayViewModel(repo) { MinRarity = Rarity.Legendary };

        await vm.RefreshForMapAsync("MAP1", CancellationToken.None);

        Assert.Equal("5% ~?", vm.Rows.Single(r => r.ItemId == 1).ChanceDisplay);
        Assert.Equal("10%", vm.Rows.Single(r => r.ItemId == 2).ChanceDisplay);
        Assert.Equal("20%", vm.Rows.Single(r => r.ItemId == 3).ChanceDisplay);
    }

    [Fact]
    public async Task RefreshForMapAsync_UsesFallbackHuntList_WhenMapHasNoMatchingDrops()
    {
        var repo = new FakeDropRepository
        {
            MapDrops =
            [
                CreateEntry(1, "Unique Only", Rarity.Unique, 0.20m),
            ],
            HuntDrops =
            [
                CreateEntry(10, "Hunt One", Rarity.Legendary, 0.05m),
                CreateEntry(11, "Hunt Two", Rarity.Legendary, 0.15m),
            ],
        };
        var vm = new OverlayViewModel(repo) { MinRarity = Rarity.Legendary };

        await vm.RefreshForMapAsync("MAP1", CancellationToken.None);

        Assert.True(vm.IsShowingFallbackHuntList);
        int[] expectedOrder = [11, 10];
        Assert.Equal(expectedOrder, vm.Rows.Select(r => r.ItemId).ToArray());
        Assert.All(vm.Rows, r => Assert.True(r.IsHuntTarget));
        Assert.All(vm.Rows, r => Assert.Contains("(Go to: Test Location)", r.EnemyName, StringComparison.Ordinal));
    }

    [Fact]
    public void UpdateHookStatus_WhenNoMapLoaded_UpdatesHeaderTextForEachStatus()
    {
        var vm = new OverlayViewModel(new FakeDropRepository());

        vm.UpdateHookStatus(GameHookStatus.Attached);
        Assert.Equal("Borderlands 2 — Attached", vm.HeaderText);

        vm.UpdateHookStatus(GameHookStatus.Ready);
        Assert.Equal("Borderlands 2 Attached — Waiting for map...", vm.HeaderText);

        vm.UpdateHookStatus(GameHookStatus.Faulted);
        Assert.Equal("Borderlands 2 Hook Faulted", vm.HeaderText);

        vm.UpdateHookStatus(GameHookStatus.WaitingForProcess);
        Assert.Equal("Waiting for Borderlands 2...", vm.HeaderText);
    }

    [Fact]
    public async Task UpdateHookStatus_WhenMapLoaded_UpdatesStatusSuffixAndResetsOnProcessExit()
    {
        var repo = new FakeDropRepository
        {
            MapDrops = [CreateEntry(1, "Hornet", Rarity.Legendary, 0.10m)],
        };
        var vm = new OverlayViewModel(repo);

        await vm.RefreshForMapAsync("Glacial_P", CancellationToken.None);

        vm.UpdateHookStatus(GameHookStatus.Ready);
        Assert.Equal("Test Location (Glacial_P) — Ready", vm.HeaderText);

        vm.UpdateHookStatus(GameHookStatus.ProcessExited);
        Assert.Null(vm.CurrentMapCode);
        Assert.Equal("Waiting for Borderlands 2...", vm.HeaderText);
    }

    [Fact]
    public async Task RefreshActiveHuntListAsync_WhenNoMapLoaded_PopulatesHuntRowsAndRaisesStateChanged()
    {
        var repo = new FakeDropRepository
        {
            HuntDrops = [CreateEntry(10, "Hornet", Rarity.Legendary, 0.10m)],
        };
        var vm = new OverlayViewModel(repo);
        bool raised = false;
        vm.StateChanged += (_, _) => raised = true;

        await vm.RefreshActiveHuntListAsync(CancellationToken.None);

        Assert.True(raised);
        Assert.True(vm.IsShowingFallbackHuntList);
        var row = Assert.Single(vm.Rows);
        Assert.Equal("Hornet", row.ItemName);
        Assert.True(row.IsHuntTarget);
    }

    [Fact]
    public async Task RefreshActiveHuntListAsync_WhenMapLoaded_RefreshesMapRowsWithUpdatedHuntStatus()
    {
        var repo = new FakeDropRepository
        {
            MapDrops = [CreateEntry(1, "Bitch", Rarity.Legendary, 0.05m)],
            HuntDrops = [],
        };
        var vm = new OverlayViewModel(repo);

        await vm.RefreshForMapAsync("Boss_Cliffs_P", CancellationToken.None);
        Assert.False(vm.Rows[0].IsHuntTarget);

        repo.HuntDrops.Add(CreateEntry(1, "Bitch", Rarity.Legendary, 0.05m));
        await vm.RefreshActiveHuntListAsync(CancellationToken.None);
        Assert.True(vm.Rows[0].IsHuntTarget);
        Assert.True(vm.Rows[0].IsInCurrentLocation);
    }

    [Fact]
    public async Task RefreshForMapAsync_IncludesBothCurrentMapDropsAndOffMapHuntItems()
    {
        var offMapHunt = new DropEntry(
            ItemId: 99,
            ItemName: "Unkempt Harold",
            Rarity: Rarity.Legendary,
            ItemType: ItemType.Pistol,
            Manufacturer: "Torgue",
            EnemyId: 299,
            EnemyName: "Savage Lee",
            EnemyKind: EnemyKind.Named,
            MapCode: "Ice_P",
            LocationName: "Three Horns - Divide",
            PoolDropChance: 0.10m,
            ItemDropChance: 0.10m,
            Verification: Verification.CommunityEstimate);

        var repo = new FakeDropRepository
        {
            MapDrops = [CreateEntry(1, "Hornet", Rarity.Legendary, 0.10m)],
            HuntDrops = [CreateEntry(1, "Hornet", Rarity.Legendary, 0.10m), offMapHunt],
        };
        var vm = new OverlayViewModel(repo);

        await vm.RefreshForMapAsync("MAP1", CancellationToken.None);

        Assert.Equal(2, vm.Rows.Count);
        Assert.Equal("Hornet", vm.Rows[0].ItemName);
        Assert.True(vm.Rows[0].IsInCurrentLocation);
        Assert.True(vm.Rows[0].IsHuntTarget);

        Assert.Equal("Unkempt Harold", vm.Rows[1].ItemName);
        Assert.False(vm.Rows[1].IsInCurrentLocation);
        Assert.True(vm.Rows[1].IsHuntTarget);
        Assert.Contains("(Go to: Three Horns - Divide)", vm.Rows[1].EnemyName, StringComparison.Ordinal);
    }

    private static DropEntry CreateEntry(
        int itemId,
        string itemName,
        Rarity rarity,
        decimal itemDropChance,
        Verification verification = Verification.CommunityEstimate)
    {
        return new DropEntry(
            itemId,
            itemName,
            rarity,
            ItemType.Pistol,
            "Jakobs",
            EnemyId: 100 + itemId,
            EnemyName: "Test Boss",
            EnemyKind.StoryBoss,
            MapCode: "MAP1",
            LocationName: "Test Location",
            PoolDropChance: itemDropChance,
            ItemDropChance: itemDropChance,
            verification);
    }

    private sealed class FakeDropRepository : IDropRepository
    {
        public List<DropEntry> MapDrops { get; init; } = [];
        public List<DropEntry> HuntDrops { get; init; } = [];

        public Task<IReadOnlyList<DropEntry>> GetDropsForMapAsync(string mapCode, Rarity minRarity, CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<DropEntry>>(MapDrops);

        public Task<IReadOnlyList<DropEntry>> GetDropsForItemAsync(int itemId, CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<DropEntry>>(MapDrops.Where(d => d.ItemId == itemId).ToArray());

        public Task<IReadOnlyList<DropEntry>> SearchAsync(string? text, Rarity minRarity, CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<DropEntry>>(MapDrops);

        public Task<IReadOnlyList<DropEntry>> SearchFilteredAsync(DropSearchFilter filter, CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<DropEntry>>(MapDrops);

        public Task<IReadOnlyList<CampaignInfo>> GetCampaignsAsync(CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<CampaignInfo>>([]);

        public Task<IReadOnlyList<DropEntry>> GetActiveHuntDropsAsync(CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<DropEntry>>(HuntDrops);

        public Task SetHuntTargetAsync(int itemId, int enemyId, bool active, CancellationToken ct) =>
            Task.CompletedTask;
    }
}
