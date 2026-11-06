using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using BorderlandsItemPoolHelper.App.Overlay;
using BorderlandsItemPoolHelper.Core;
using DevExpress.XtraBars;
using Microsoft.Extensions.Logging;

namespace BorderlandsItemPoolHelper.App.Main;

public sealed class MainGridRow
{
    public int ItemId { get; set; }
    public bool IsHuntTarget { get; set; }
    public string ItemName { get; set; } = string.Empty;
    public Rarity Rarity { get; set; }
    public ItemType ItemType { get; set; }
    public string? Manufacturer { get; set; }
    public string EnemyName { get; set; } = string.Empty;
    public EnemyKind EnemyKind { get; set; }
    public string LocationName { get; set; } = string.Empty;
    public string MapCode { get; set; } = string.Empty;
    public decimal ItemDropChance { get; set; }
    public string ChanceDisplay { get; set; } = string.Empty;
    public int Kills50 { get; set; }
    public int Kills90 { get; set; }
    public Verification Verification { get; set; }
}

#pragma warning disable CA1848
public partial class MainForm : DevExpress.XtraBars.Ribbon.RibbonForm
{
    private readonly IDropRepository _repository;
    private readonly ILocationProvider _locationProvider;
    private readonly OverlayForm _overlayForm;
    private readonly OverlayViewModel _overlayViewModel;
    private readonly ILogger<MainForm> _logger;
    private bool _tipShown;

    public MainForm(
        IDropRepository repository,
        ILocationProvider locationProvider,
        OverlayForm overlayForm,
        OverlayViewModel overlayViewModel,
        ILogger<MainForm> logger)
    {
        ArgumentNullException.ThrowIfNull(repository);
        ArgumentNullException.ThrowIfNull(locationProvider);
        ArgumentNullException.ThrowIfNull(overlayForm);
        ArgumentNullException.ThrowIfNull(overlayViewModel);
        ArgumentNullException.ThrowIfNull(logger);

        _repository = repository;
        _locationProvider = locationProvider;
        _overlayForm = overlayForm;
        _overlayViewModel = overlayViewModel;
        _logger = logger;

        InitializeComponent();

        _locationProvider.StatusChanged += OnLocationStatusChanged;
        _locationProvider.LocationChanged += OnLocationChanged;
        _btnLegendaryOnly.Down = true;
        Load += OnFormLoad;
    }

    private void OnFormLoad(object? sender, EventArgs e)
    {
        if (!_tipShown)
        {
            _tipShown = true;
            _statusTipItem.Caption =
                "Tip: Run Borderlands 2 in Windowed or Borderless Windowed mode so the overlay stays visible (Ctrl+Shift+O toggle, Ctrl+Shift+L lock).";
        }

        UpdateHookStatusCaption(_locationProvider.Status, _overlayViewModel.CurrentMapCode);
        _ = ReloadGridSafeAsync();
    }

    private void OnLocationStatusChanged(object? sender, GameHookStatus status)
    {
        RunOnUiThread(() => UpdateHookStatusCaption(status, _overlayViewModel.CurrentMapCode));
    }

    private void OnLocationChanged(object? sender, GameLocation location)
    {
        ArgumentNullException.ThrowIfNull(location);
        RunOnUiThread(() => UpdateHookStatusCaption(_locationProvider.Status, location.MapCode));
    }

    private void RunOnUiThread(Action action)
    {
        ArgumentNullException.ThrowIfNull(action);

        if (IsDisposed || Disposing)
        {
            return;
        }

        if (InvokeRequired)
        {
            if (IsHandleCreated)
            {
                BeginInvoke(action);
            }

            return;
        }

        action();
    }

    private void UpdateHookStatusCaption(GameHookStatus status, string? mapCode)
    {
        _statusHookItem.Caption = string.IsNullOrWhiteSpace(mapCode)
            ? $"Hook: {status}"
            : $"Hook: {status} | Map: {mapCode}";
    }

    private void OnToggleOverlayItemClick(object? sender, ItemClickEventArgs e)
    {
        _overlayForm.Visible = !_overlayForm.Visible;
    }

    private void OnToggleLockItemClick(object? sender, ItemClickEventArgs e)
    {
        _overlayForm.SetClickThrough(!_overlayForm.IsClickThrough);
    }

    private void OnLegendaryOnlyItemClick(object? sender, ItemClickEventArgs e)
    {
        _ = ReloadGridSafeAsync();
    }

    private void OnRefreshItemClick(object? sender, ItemClickEventArgs e)
    {
        _ = ReloadGridSafeAsync();
    }

    private void OnGridCellValueChanged(object? sender, DevExpress.XtraGrid.Views.Base.CellValueChangedEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);
        if (e.Column is null || e.Column.FieldName != nameof(MainGridRow.IsHuntTarget))
        {
            return;
        }

        if (_gridView.GetRow(e.RowHandle) is MainGridRow row)
        {
            _ = UpdateHuntTargetSafeAsync(row.ItemId, row.IsHuntTarget);
        }
    }

    private async Task ReloadGridSafeAsync()
    {
        try
        {
            await ReloadGridAsync().ConfigureAwait(true);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to reload loot pool grid.");
            _statusTipItem.Caption = "Error reloading loot pool: " + ex.Message;
        }
    }

    private async Task ReloadGridAsync()
    {
        var rarity = _btnLegendaryOnly.Down ? Rarity.Legendary : Rarity.Common;
        var rows = await _repository.SearchAsync(null, rarity, CancellationToken.None).ConfigureAwait(true);
        var huntDrops = await _repository.GetActiveHuntDropsAsync(CancellationToken.None).ConfigureAwait(true);
        var huntIds = new HashSet<int>(huntDrops.Select(d => d.ItemId));

        var display = rows
            .Select(entry => MapRow(entry, huntIds.Contains(entry.ItemId)))
            .ToList();

        _gridControl.DataSource = display;
        _gridView.RefreshData();
        _statusTipItem.Caption = $"Loaded {display.Count} drops ({rarity}+).";
    }

    private static MainGridRow MapRow(DropEntry entry, bool isHuntTarget)
    {
        ArgumentNullException.ThrowIfNull(entry);
        var overlayRow = OverlayViewModel.ToOverlayRow(entry, isHuntTarget);
        return new MainGridRow
        {
            ItemId = entry.ItemId,
            IsHuntTarget = isHuntTarget,
            ItemName = entry.ItemName,
            Rarity = entry.Rarity,
            ItemType = entry.ItemType,
            Manufacturer = entry.Manufacturer,
            EnemyName = entry.EnemyName,
            EnemyKind = entry.EnemyKind,
            LocationName = entry.LocationName,
            MapCode = entry.MapCode,
            ItemDropChance = entry.ItemDropChance,
            ChanceDisplay = overlayRow.ChanceDisplay,
            Kills50 = overlayRow.Kills50,
            Kills90 = overlayRow.Kills90,
            Verification = entry.Verification,
        };
    }

    private async Task UpdateHuntTargetSafeAsync(int itemId, bool active)
    {
        try
        {
            await _repository.SetHuntTargetAsync(itemId, active, CancellationToken.None).ConfigureAwait(true);

            if (_overlayViewModel.CurrentMapCode is not null)
            {
                await _overlayViewModel.RefreshForMapAsync(_overlayViewModel.CurrentMapCode, CancellationToken.None).ConfigureAwait(true);
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to update hunt target for item {ItemId}.", itemId);
            _statusTipItem.Caption = "Error updating hunt target: " + ex.Message;
        }
    }
}
#pragma warning restore CA1848

