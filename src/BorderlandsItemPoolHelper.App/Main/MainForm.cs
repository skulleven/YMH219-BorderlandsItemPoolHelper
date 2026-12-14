using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using BorderlandsItemPoolHelper.App.Overlay;
using BorderlandsItemPoolHelper.App.Theme;
using BorderlandsItemPoolHelper.Core;
using DevExpress.XtraEditors;
using DevExpress.XtraGrid.Views.Base;
using DevExpress.XtraGrid.Views.Grid;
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
public partial class MainForm : XtraForm
{
    private readonly IDropRepository _repository;
    private readonly ILocationProvider _locationProvider;
    private readonly OverlayForm _overlayForm;
    private readonly OverlayViewModel _overlayViewModel;
    private readonly ILogger<MainForm> _logger;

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
        Load += OnFormLoad;
    }

    private void OnFormLoad(object? sender, EventArgs e)
    {
        UpdateHookStatusDisplay(_locationProvider.Status, _overlayViewModel.CurrentMapCode);
        _ = ReloadGridSafeAsync();
    }

    private void OnLocationStatusChanged(object? sender, GameHookStatus status)
    {
        RunOnUiThread(() => UpdateHookStatusDisplay(status, _overlayViewModel.CurrentMapCode));
    }

    private void OnLocationChanged(object? sender, GameLocation location)
    {
        ArgumentNullException.ThrowIfNull(location);
        RunOnUiThread(() => UpdateHookStatusDisplay(_locationProvider.Status, location.MapCode));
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

    private void UpdateHookStatusDisplay(GameHookStatus status, string? mapCode)
    {
        _lblHookStatus.Text = $"HOOK: {status.ToString().ToUpperInvariant()}";
        _lblMapStatus.Text = string.IsNullOrWhiteSpace(mapCode)
            ? "MAP: MAIN MENU"
            : $"MAP: {mapCode.ToUpperInvariant()}";
    }

    private void OnToggleOverlayClick(object? sender, EventArgs e)
    {
        if (!_overlayForm.IsDisposed)
        {
            _overlayForm.Visible = !_overlayForm.Visible;
        }
    }

    private void OnToggleLockClick(object? sender, EventArgs e)
    {
        if (_overlayForm.IsDisposed)
        {
            return;
        }

        _overlayForm.SetClickThrough(!_overlayForm.IsClickThrough);
        _btnToggleLock.Text = _overlayForm.IsClickThrough
            ? "UNLOCK OVERLAY [L]"
            : "LOCK OVERLAY [L]";
    }

    private void OnLegendaryOnlyChanged(object? sender, EventArgs e)
    {
        BorderlandsTheme.ApplyCheckButtonStyle(_btnLegendaryOnly);
        _ = ReloadGridSafeAsync();
    }

    private void OnRefreshClick(object? sender, EventArgs e)
    {
        _ = ReloadGridSafeAsync();
    }

    private void OnSearchTextChanged(object? sender, EventArgs e)
    {
        _ = ReloadGridSafeAsync();
    }

    private void OnClearSearchClick(object? sender, EventArgs e)
    {
        _txtSearch.Text = string.Empty;
    }

    private void OnGridViewRowCellStyle(object sender, RowCellStyleEventArgs e)
    {
        if (e.RowHandle < 0 || e.RowHandle == _gridView.FocusedRowHandle)
        {
            return;
        }

        if (_gridView.GetRow(e.RowHandle) is not MainGridRow row)
        {
            return;
        }

        if (e.Column.FieldName is nameof(MainGridRow.ItemName) or nameof(MainGridRow.Rarity))
        {
            e.Appearance.ForeColor = BorderlandsTheme.GetRarityColor(row.Rarity);
            e.Appearance.Options.UseForeColor = true;
        }

        if (row.IsHuntTarget)
        {
            e.Appearance.FontStyleDelta = FontStyle.Bold;
        }
    }

    private void OnGridCellValueChanged(object? sender, CellValueChangedEventArgs e)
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
            _lblDropCount.Text = "LOAD ERROR";
        }
    }

    private async Task ReloadGridAsync()
    {
        string? query = string.IsNullOrWhiteSpace(_txtSearch.Text) ? null : _txtSearch.Text.Trim();
        Rarity rarity = _btnLegendaryOnly.Checked ? Rarity.Legendary : Rarity.Common;

        var rows = await _repository.SearchAsync(query, rarity, CancellationToken.None).ConfigureAwait(true);
        var huntDrops = await _repository.GetActiveHuntDropsAsync(CancellationToken.None).ConfigureAwait(true);
        var huntIds = new HashSet<int>(huntDrops.Select(d => d.ItemId));

        var display = rows
            .Select(entry => MapRow(entry, huntIds.Contains(entry.ItemId)))
            .ToList();

        _gridControl.DataSource = display;
        _gridView.RefreshData();
        _lblDropCount.Text = $"{display.Count} DROPS ({rarity.ToString().ToUpperInvariant()}+)";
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
            _lblDropCount.Text = "HUNT SAVE ERROR";
        }
    }
}
#pragma warning restore CA1848
