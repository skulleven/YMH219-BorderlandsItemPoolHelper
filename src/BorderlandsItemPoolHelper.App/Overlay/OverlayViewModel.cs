using System;
using System.Collections.Generic;
using System.Globalization;
using System.Threading;
using System.Threading.Tasks;
using BorderlandsItemPoolHelper.Core;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace BorderlandsItemPoolHelper.App.Overlay;

public sealed record OverlayRow(
    int ItemId,
    string ItemName,
    Rarity Rarity,
    string EnemyName,
    string LocationName,
    string MapCode,
    decimal ItemDropChance,
    string ChanceDisplay,
    int Kills50,
    int Kills90,
    bool IsHuntTarget,
    Verification Verification,
    bool IsInCurrentLocation = true);

#pragma warning disable CA1848
public sealed class OverlayViewModel
{
    private readonly IDropRepository _repository;
    private readonly ILogger<OverlayViewModel> _logger;

    public OverlayViewModel(IDropRepository repository)
        : this(repository, NullLogger<OverlayViewModel>.Instance)
    {
    }

    public OverlayViewModel(IDropRepository repository, ILogger<OverlayViewModel> logger)
    {
        ArgumentNullException.ThrowIfNull(repository);
        ArgumentNullException.ThrowIfNull(logger);
        _repository = repository;
        _logger = logger;
        HeaderText = "Waiting for Borderlands 2...";
        MinRarity = Rarity.Legendary;
        HookStatus = GameHookStatus.WaitingForProcess;
        Rows = Array.Empty<OverlayRow>();
    }

    public event EventHandler? StateChanged;

    public string? CurrentMapCode { get; private set; }

    public string HeaderText { get; private set; }

    public bool IsShowingFallbackHuntList { get; private set; }

    public GameHookStatus HookStatus { get; private set; }

    public Rarity MinRarity { get; set; }

    public IReadOnlyList<OverlayRow> Rows { get; private set; }

    public async Task RefreshForMapAsync(string mapCode, CancellationToken ct)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(mapCode);

        _logger.LogDebug("Refreshing overlay for map {MapCode} with MinRarity {MinRarity}", mapCode, MinRarity);

        var mapDrops = await _repository.GetDropsForMapAsync(mapCode, MinRarity, ct).ConfigureAwait(false);
        var huntDrops = await _repository.GetActiveHuntDropsAsync(ct).ConfigureAwait(false);

        var huntKeys = new HashSet<(int ItemId, int EnemyId)>();
        foreach (var drop in huntDrops)
        {
            huntKeys.Add((drop.ItemId, drop.EnemyId));
        }

        var filteredMapDrops = FilterAndSort(mapDrops);
        var filteredHuntDrops = FilterAndSort(huntDrops);

        CurrentMapCode = mapCode;

        if (filteredMapDrops.Count > 0)
        {
            IsShowingFallbackHuntList = false;
            HeaderText = $"{filteredMapDrops[0].LocationName} ({mapCode}) — {HookStatus}";
            var rows = new List<OverlayRow>(filteredMapDrops.Count + filteredHuntDrops.Count);
            foreach (var drop in filteredMapDrops)
            {
                rows.Add(ToOverlayRow(drop, huntKeys.Contains((drop.ItemId, drop.EnemyId)), isInCurrentLocation: true));
            }

            foreach (var drop in filteredHuntDrops)
            {
                if (string.Equals(drop.MapCode, mapCode, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                var row = ToOverlayRow(drop, isHuntTarget: true, isInCurrentLocation: false);
                rows.Add(row with { EnemyName = $"{drop.EnemyName} (Go to: {drop.LocationName})" });
            }

            Rows = rows;
        }
        else
        {
            IsShowingFallbackHuntList = true;
            var fallbackRows = new List<OverlayRow>(filteredHuntDrops.Count);
            foreach (var drop in filteredHuntDrops)
            {
                var row = ToOverlayRow(drop, isHuntTarget: true, isInCurrentLocation: false);
                fallbackRows.Add(row with { EnemyName = $"{drop.EnemyName} (Go to: {drop.LocationName})" });
            }

            Rows = fallbackRows;
            HeaderText = $"No drops on {mapCode} — Showing Active Hunt List ({HookStatus})";
        }

        _logger.LogDebug("Overlay refreshed for map {MapCode}: {RowCount} rows, fallback={IsFallback}", mapCode, Rows.Count, IsShowingFallbackHuntList);
        StateChanged?.Invoke(this, EventArgs.Empty);
    }

    public async Task RefreshActiveHuntListAsync(CancellationToken ct)
    {
        if (CurrentMapCode is not null)
        {
            await RefreshForMapAsync(CurrentMapCode, ct).ConfigureAwait(false);
            return;
        }

        _logger.LogDebug("Refreshing overlay active hunt list without an active map.");
        var huntDrops = await _repository.GetActiveHuntDropsAsync(ct).ConfigureAwait(false);
        var fallbackRows = new List<OverlayRow>();
        foreach (var drop in FilterAndSort(huntDrops))
        {
            var row = ToOverlayRow(drop, isHuntTarget: true, isInCurrentLocation: false);
            fallbackRows.Add(row with { EnemyName = $"{drop.EnemyName} (Go to: {drop.LocationName})" });
        }

        IsShowingFallbackHuntList = true;
        Rows = fallbackRows;
        StateChanged?.Invoke(this, EventArgs.Empty);
    }

    public void UpdateHookStatus(GameHookStatus status)
    {
        _logger.LogDebug("Hook status updated to {Status}", status);
        HookStatus = status;

        if (status is GameHookStatus.WaitingForProcess or GameHookStatus.ProcessExited)
        {
            CurrentMapCode = null;
            HeaderText = "Waiting for Borderlands 2...";
        }
        else if (CurrentMapCode is null)
        {
            HeaderText = status switch
            {
                GameHookStatus.Attached or GameHookStatus.ResolvingSymbols => $"Borderlands 2 — {status}",
                GameHookStatus.Ready => "Borderlands 2 Attached — Waiting for map...",
                GameHookStatus.Faulted => "Borderlands 2 Hook Faulted",
                _ => $"Borderlands 2 — {status}",
            };
        }
        else if (IsShowingFallbackHuntList)
        {
            HeaderText = $"No drops on {CurrentMapCode} — Showing Active Hunt List ({HookStatus})";
        }
        else if (Rows.Count > 0)
        {
            HeaderText = $"{Rows[0].LocationName} ({CurrentMapCode}) — {HookStatus}";
        }

        StateChanged?.Invoke(this, EventArgs.Empty);
    }

    public static OverlayRow ToOverlayRow(DropEntry entry, bool isHuntTarget, bool isInCurrentLocation = true)
    {
        ArgumentNullException.ThrowIfNull(entry);

        var kills50 = DropMath.KillsForConfidence(entry.ItemDropChance, 0.5);
        var kills90 = DropMath.KillsForConfidence(entry.ItemDropChance, 0.9);

        var pct = (entry.ItemDropChance * 100m).ToString("0.##", CultureInfo.InvariantCulture) + "%";
        if (entry.Verification == Verification.Unverified)
        {
            pct += " ~?";
        }

        return new OverlayRow(
            entry.ItemId,
            entry.ItemName,
            entry.Rarity,
            entry.EnemyName,
            entry.LocationName,
            entry.MapCode,
            entry.ItemDropChance,
            pct,
            kills50,
            kills90,
            isHuntTarget,
            entry.Verification,
            isInCurrentLocation);
    }

    private List<DropEntry> FilterAndSort(IReadOnlyList<DropEntry> drops)
    {
        var filtered = new List<DropEntry>();
        foreach (var drop in drops)
        {
            if (drop.Rarity >= MinRarity)
            {
                filtered.Add(drop);
            }
        }

        filtered.Sort(static (a, b) =>
        {
            var byChance = b.ItemDropChance.CompareTo(a.ItemDropChance);
            return byChance != 0 ? byChance : string.CompareOrdinal(a.ItemName, b.ItemName);
        });

        return filtered;
    }
}
#pragma warning restore CA1848
