using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using BorderlandsItemPoolHelper.App.Chat;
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
    public int EnemyId { get; set; }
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
    private readonly OverlaySettingsStore _overlaySettingsStore;
    private readonly ChatTabControl _chatTabControl;
    private readonly SettingsTabControl _settingsTabControl;
    private readonly ILogger<MainForm> _logger;
    private bool _suppressFilterReload;

    private sealed record RarityFilterOption(Rarity? Value, string Label)
    {
        public override string ToString() => Label;
    }

    private sealed record DlcFilterOption(string? Code, string Label)
    {
        public override string ToString() => Label;
    }

    public MainForm(
        IDropRepository repository,
        ILocationProvider locationProvider,
        OverlayForm overlayForm,
        OverlayViewModel overlayViewModel,
        OverlaySettingsStore overlaySettingsStore,
        ChatTabControl chatTabControl,
        SettingsTabControl settingsTabControl,
        ILogger<MainForm> logger)
    {
        ArgumentNullException.ThrowIfNull(repository);
        ArgumentNullException.ThrowIfNull(locationProvider);
        ArgumentNullException.ThrowIfNull(overlayForm);
        ArgumentNullException.ThrowIfNull(overlayViewModel);
        ArgumentNullException.ThrowIfNull(overlaySettingsStore);
        ArgumentNullException.ThrowIfNull(chatTabControl);
        ArgumentNullException.ThrowIfNull(settingsTabControl);
        ArgumentNullException.ThrowIfNull(logger);

        _repository = repository;
        _locationProvider = locationProvider;
        _overlayForm = overlayForm;
        _overlayViewModel = overlayViewModel;
        _overlaySettingsStore = overlaySettingsStore;
        _chatTabControl = chatTabControl;
        _settingsTabControl = settingsTabControl;
        _logger = logger;

        InitializeComponent();
        InitializeFilterCombos();

        _locationProvider.StatusChanged += OnLocationStatusChanged;
        _locationProvider.LocationChanged += OnLocationChanged;
        _overlayForm.VisibleChanged += OnOverlayStateChanged;
        _overlayForm.ClickThroughChanged += OnOverlayClickThroughChanged;
        _overlaySettingsStore.SettingsChanged += OnOverlaySettingsChanged;
        Load += OnFormLoad;
    }

    private void OnFormLoad(object? sender, EventArgs e)
    {
        _tabControl.SelectedTabPage = _tabLootPools;
        SyncOverlayButtonStates();
        UpdateHookStatusDisplay(_locationProvider.Status, _overlayViewModel.CurrentMapCode);
        _ = LoadCampaignsSafeAsync();
        _ = ReloadGridSafeAsync();
        _ = RefreshOverlayHuntListSafeAsync();
    }

    private void InitializeFilterCombos()
    {
        _suppressFilterReload = true;
        try
        {
            _cmbRarity.Properties.Items.BeginUpdate();
            try
            {
                _cmbRarity.Properties.Items.Clear();
                _cmbRarity.Properties.Items.Add(new RarityFilterOption(null, "All Rarities"));
                _cmbRarity.Properties.Items.Add(new RarityFilterOption(Rarity.Rare, "Rare"));
                _cmbRarity.Properties.Items.Add(new RarityFilterOption(Rarity.Epic, "Epic"));
                _cmbRarity.Properties.Items.Add(new RarityFilterOption(Rarity.ETech, "E-Tech"));
                _cmbRarity.Properties.Items.Add(new RarityFilterOption(Rarity.Unique, "Unique"));
                _cmbRarity.Properties.Items.Add(new RarityFilterOption(Rarity.Legendary, "Legendary"));
                _cmbRarity.Properties.Items.Add(new RarityFilterOption(Rarity.Seraph, "Seraph"));
                _cmbRarity.Properties.Items.Add(new RarityFilterOption(Rarity.Pearlescent, "Pearlescent"));
                _cmbRarity.Properties.Items.Add(new RarityFilterOption(Rarity.Effervescent, "Effervescent"));
            }
            finally
            {
                _cmbRarity.Properties.Items.EndUpdate();
            }

            _cmbRarity.SelectedIndex = 0;

            _cmbDlc.Properties.Items.BeginUpdate();
            try
            {
                _cmbDlc.Properties.Items.Clear();
                _cmbDlc.Properties.Items.Add(new DlcFilterOption(null, "All DLCs"));
            }
            finally
            {
                _cmbDlc.Properties.Items.EndUpdate();
            }

            _cmbDlc.SelectedIndex = 0;
        }
        finally
        {
            _suppressFilterReload = false;
        }
    }

    private async Task LoadCampaignsSafeAsync()
    {
        try
        {
            IReadOnlyList<CampaignInfo> campaigns =
                await _repository.GetCampaignsAsync(CancellationToken.None).ConfigureAwait(true);

            _suppressFilterReload = true;
            try
            {
                _cmbDlc.Properties.Items.BeginUpdate();
                try
                {
                    _cmbDlc.Properties.Items.Clear();
                    _cmbDlc.Properties.Items.Add(new DlcFilterOption(null, "All DLCs"));
                    foreach (CampaignInfo campaign in campaigns)
                    {
                        _cmbDlc.Properties.Items.Add(new DlcFilterOption(campaign.Code, campaign.DisplayName));
                    }
                }
                finally
                {
                    _cmbDlc.Properties.Items.EndUpdate();
                }

                _cmbDlc.SelectedIndex = 0;
            }
            finally
            {
                _suppressFilterReload = false;
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to load DLC campaigns.");
        }
    }

    private void SyncOverlayButtonStates()
    {
        if (_overlayForm.IsDisposed)
        {
            return;
        }

        OverlaySettings settings = _overlaySettingsStore.Current;
        string overlayKey = settings.ToggleOverlayHotkey.FormatDisplay().ToUpperInvariant();
        string lockKey = settings.ToggleLockHotkey.FormatDisplay().ToUpperInvariant();

        bool overlayVisible = _overlayForm.Visible;
        _btnToggleOverlay.Text = overlayVisible ? $"OVERLAY: ON [{overlayKey}]" : $"OVERLAY: OFF [{overlayKey}]";
        BorderlandsTheme.ApplyButtonStyle(_btnToggleOverlay, highlighted: overlayVisible);

        bool unlocked = !_overlayForm.IsClickThrough;
        _btnToggleLock.Text = unlocked ? $"LOCK OVERLAY [{lockKey}]" : $"UNLOCK OVERLAY [{lockKey}]";
        BorderlandsTheme.ApplyButtonStyle(_btnToggleLock, highlighted: unlocked);
    }

    private void OnOverlaySettingsChanged(object? sender, OverlaySettings settings) =>
        RunOnUiThread(SyncOverlayButtonStates);

    private void OnOverlayStateChanged(object? sender, EventArgs e) =>
        RunOnUiThread(SyncOverlayButtonStates);

    private void OnOverlayClickThroughChanged(object? sender, bool isClickThrough) =>
        RunOnUiThread(SyncOverlayButtonStates);

    private void OnHuntCheckEditValueChanged(object? sender, EventArgs e) =>
        _gridView.PostEditor();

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
            SyncOverlayButtonStates();
        }
    }

    private void OnToggleLockClick(object? sender, EventArgs e)
    {
        if (_overlayForm.IsDisposed)
        {
            return;
        }

        _overlayForm.SetClickThrough(!_overlayForm.IsClickThrough);
        SyncOverlayButtonStates();
    }

    private void OnRefreshClick(object? sender, EventArgs e)
    {
        _ = ReloadGridSafeAsync();
    }

    private void OnFilterChanged(object? sender, EventArgs e)
    {
        if (_suppressFilterReload)
        {
            return;
        }

        _ = ReloadGridSafeAsync();
    }

    private void OnClearSearchClick(object? sender, EventArgs e)
    {
        _suppressFilterReload = true;
        try
        {
            _txtItemSearch.Text = string.Empty;
            _txtLocationSearch.Text = string.Empty;
            _cmbRarity.SelectedIndex = 0;
            _cmbDlc.SelectedIndex = 0;
        }
        finally
        {
            _suppressFilterReload = false;
        }

        _ = ReloadGridSafeAsync();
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
            _ = UpdateHuntTargetSafeAsync(row.ItemId, row.EnemyId, row.IsHuntTarget);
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

    private DropSearchFilter BuildActiveFilter()
    {
        string? itemName = string.IsNullOrWhiteSpace(_txtItemSearch.Text) ? null : _txtItemSearch.Text.Trim();
        string? locationName = string.IsNullOrWhiteSpace(_txtLocationSearch.Text) ? null : _txtLocationSearch.Text.Trim();
        Rarity? exactRarity = (_cmbRarity.SelectedItem as RarityFilterOption)?.Value;
        string? campaignCode = (_cmbDlc.SelectedItem as DlcFilterOption)?.Code;

        return new DropSearchFilter(itemName, locationName, exactRarity, Rarity.Common, campaignCode);
    }

    private async Task ReloadGridAsync()
    {
        DropSearchFilter filter = BuildActiveFilter();

        var rows = await _repository.SearchFilteredAsync(filter, CancellationToken.None).ConfigureAwait(true);
        var huntDrops = await _repository.GetActiveHuntDropsAsync(CancellationToken.None).ConfigureAwait(true);
        var huntKeys = new HashSet<(int ItemId, int EnemyId)>(huntDrops.Select(d => (d.ItemId, d.EnemyId)));

        var display = rows
            .Select(entry => MapRow(entry, huntKeys.Contains((entry.ItemId, entry.EnemyId))))
            .ToList();

        _gridControl.DataSource = display;
        _gridView.RefreshData();
        _lblDropCount.Text = filter.ExactRarity.HasValue
            ? $"{display.Count} DROPS ({filter.ExactRarity.Value.ToString().ToUpperInvariant()})"
            : $"{display.Count} DROPS";
    }

    private static MainGridRow MapRow(DropEntry entry, bool isHuntTarget)
    {
        ArgumentNullException.ThrowIfNull(entry);
        var overlayRow = OverlayViewModel.ToOverlayRow(entry, isHuntTarget);
        return new MainGridRow
        {
            ItemId = entry.ItemId,
            EnemyId = entry.EnemyId,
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

    private async Task UpdateHuntTargetSafeAsync(int itemId, int enemyId, bool active)
    {
        try
        {
            await _repository.SetHuntTargetAsync(itemId, enemyId, active, CancellationToken.None).ConfigureAwait(true);
            await _overlayViewModel.RefreshActiveHuntListAsync(CancellationToken.None).ConfigureAwait(true);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to update hunt target for item {ItemId} (enemy {EnemyId}).", itemId, enemyId);
            _lblDropCount.Text = "HUNT SAVE ERROR";
        }
    }

    private async Task RefreshOverlayHuntListSafeAsync()
    {
        try
        {
            await _overlayViewModel.RefreshActiveHuntListAsync(CancellationToken.None).ConfigureAwait(true);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to refresh overlay hunt list.");
        }
    }
}
#pragma warning restore CA1848
