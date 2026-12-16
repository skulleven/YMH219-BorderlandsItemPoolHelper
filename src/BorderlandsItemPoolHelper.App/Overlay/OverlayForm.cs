using System;
using System.ComponentModel;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using BorderlandsItemPoolHelper.App.Theme;
using BorderlandsItemPoolHelper.Core;
using DevExpress.XtraEditors;
using DevExpress.XtraGrid.Views.Grid;
using Microsoft.Extensions.Logging;

namespace BorderlandsItemPoolHelper.App.Overlay;

#pragma warning disable CA1848
public partial class OverlayForm : XtraForm
{
    private const int WsExLayered = 0x00080000;
    private const int WsExToolWindow = 0x00000080;
    private const int WsExTransparent = 0x00000020;
    private const int WmHotkey = 0x0312;
    private const int WmNclButtonDown = 0x00A1;
    private const int HtCaption = 0x0002;
    private const int HotkeyToggleVisibleId = 1;
    private const int HotkeyToggleClickThroughId = 2;

    private readonly OverlayViewModel _viewModel;
    private readonly ILocationProvider _locationProvider;
    private readonly OverlaySettingsStore _settingsStore;
    private readonly ILogger<OverlayForm> _logger;

    private bool _hotkeysRegistered;

    [LibraryImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool RegisterHotKey(nint hWnd, int id, uint fsModifiers, uint vk);

    [LibraryImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool UnregisterHotKey(nint hWnd, int id);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool ReleaseCapture();

    [LibraryImport("user32.dll", SetLastError = true)]
    private static partial nint SendMessageW(nint hWnd, int msg, nint wParam, nint lParam);

    public event EventHandler<bool>? ClickThroughChanged;

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public bool IsClickThrough { get; private set; } = true;

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public (bool ToggleOverlayOk, bool ToggleLockOk) LastHotkeyRegistrationResult { get; private set; }

    public OverlayForm(
        OverlayViewModel viewModel,
        ILocationProvider locationProvider,
        OverlaySettingsStore settingsStore,
        ILogger<OverlayForm> logger)
    {
        ArgumentNullException.ThrowIfNull(viewModel);
        ArgumentNullException.ThrowIfNull(locationProvider);
        ArgumentNullException.ThrowIfNull(settingsStore);
        ArgumentNullException.ThrowIfNull(logger);

        _viewModel = viewModel;
        _locationProvider = locationProvider;
        _settingsStore = settingsStore;
        _logger = logger;

        InitializeComponent();
        ConfigureWindow();

        _viewModel.StateChanged += OnViewModelStateChanged;
        _locationProvider.LocationChanged += OnLocationChanged;
        _locationProvider.StatusChanged += OnStatusChanged;
        _settingsStore.SettingsChanged += OnOverlaySettingsChanged;

        SetClickThrough(true);
        BindState();
    }

    protected override CreateParams CreateParams
    {
        get
        {
            CreateParams cp = base.CreateParams;
            cp.ExStyle |= WsExLayered | WsExToolWindow;
            if (IsClickThrough)
            {
                cp.ExStyle |= WsExTransparent;
            }

            return cp;
        }
    }

    public void SetClickThrough(bool enabled)
    {
        IsClickThrough = enabled;
        UpdateStyles();
        _lblLockBadge.Text = enabled ? "LOCK" : "DRAG";
        _lblLockBadge.Appearance.BackColor = enabled
            ? BorderlandsTheme.AccentGold
            : BorderlandsTheme.AccentYellow;
        _headerLabel.Text = BuildHeaderText();
        ClickThroughChanged?.Invoke(this, enabled);
    }

    public (bool ToggleOverlayOk, bool ToggleLockOk) ApplySettings(OverlaySettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);

        Opacity = OverlaySettings.ClampOpacity(settings.Opacity);

        if (IsHandleCreated)
        {
            UnregisterHotkeys();
            RegisterHotkeys();
        }

        _headerLabel.Text = BuildHeaderText();
        return LastHotkeyRegistrationResult;
    }

    private void OnOverlaySettingsChanged(object? sender, OverlaySettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        RunOnUiThread(() => ApplySettings(settings));
    }

    private void ConfigureWindow()
    {
        FormBorderStyle = FormBorderStyle.None;
        TopMost = true;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.Manual;
        Opacity = OverlaySettings.ClampOpacity(_settingsStore.Current.Opacity);
        Size = new Size(680, 290);
        Location = new Point(32, 32);
        BackColor = BorderlandsTheme.EchoDarker;
    }

    private string BuildHeaderText()
    {
        string lockKey = _settingsStore.Current.ToggleLockHotkey.FormatDisplay().ToUpperInvariant();
        string mode = IsClickThrough ? "[LOCKED]" : $"[DRAG — {lockKey} TO LOCK]";
        return $"{mode}  {_viewModel.HeaderText}".ToUpperInvariant();
    }

    private void OnDragSurfaceMouseDown(object? sender, MouseEventArgs e)
    {
        if (e.Button != MouseButtons.Left || IsClickThrough)
        {
            return;
        }

        ReleaseCapture();
        _ = SendMessageW(Handle, WmNclButtonDown, HtCaption, 0);
    }

    private void RunOnUiThread(Action action)
    {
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

    private void OnViewModelStateChanged(object? sender, EventArgs e)
    {
        RunOnUiThread(BindState);
    }

    private void BindState()
    {
        _headerLabel.Text = BuildHeaderText();
        _gridControl.DataSource = _viewModel.Rows;
        _gridView.RefreshData();
    }

    private void OnLocationChanged(object? sender, GameLocation location)
    {
        ArgumentNullException.ThrowIfNull(location);
        RunOnUiThread(() => _ = RefreshMapSafeAsync(location.MapCode));
    }

    private void OnStatusChanged(object? sender, GameHookStatus status)
    {
        RunOnUiThread(() => _viewModel.UpdateHookStatus(status));
    }

    private async Task RefreshMapSafeAsync(string mapCode)
    {
        try
        {
            await _viewModel.RefreshForMapAsync(mapCode, CancellationToken.None).ConfigureAwait(true);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to refresh map for map code {MapCode}.", mapCode);
        }
    }

    private void OnGridViewRowCellStyle(object sender, RowCellStyleEventArgs e)
    {
        if (e.RowHandle < 0)
        {
            return;
        }

        if (_gridView.GetRow(e.RowHandle) is not OverlayRow row)
        {
            return;
        }

        if (e.Column.FieldName == nameof(OverlayRow.ItemName))
        {
            e.Appearance.ForeColor = BorderlandsTheme.GetRarityColor(row.Rarity);
            e.Appearance.Options.UseForeColor = true;
        }

        if (row.IsInCurrentLocation)
        {
            e.Appearance.FontStyleDelta = FontStyle.Bold;
        }
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        RegisterHotkeys();
    }

    protected override void OnHandleDestroyed(EventArgs e)
    {
        UnregisterHotkeys();
        base.OnHandleDestroyed(e);
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        _settingsStore.SettingsChanged -= OnOverlaySettingsChanged;
        UnregisterHotkeys();
        base.OnFormClosing(e);
    }

    private void RegisterHotkeys()
    {
        if (_hotkeysRegistered || !IsHandleCreated)
        {
            return;
        }

        HotkeyBinding toggleOverlay = _settingsStore.Current.ToggleOverlayHotkey;
        HotkeyBinding toggleLock = _settingsStore.Current.ToggleLockHotkey;

        bool first = RegisterHotKey(
            Handle,
            HotkeyToggleVisibleId,
            toggleOverlay.ToWin32Modifiers(),
            toggleOverlay.ToWin32VirtualKey());
        bool second = RegisterHotKey(
            Handle,
            HotkeyToggleClickThroughId,
            toggleLock.ToWin32Modifiers(),
            toggleLock.ToWin32VirtualKey());
        _hotkeysRegistered = first || second;
        LastHotkeyRegistrationResult = (first, second);

        if (!first)
        {
            _logger.LogWarning(
                "Failed to register {Hotkey} overlay toggle hotkey. Win32 error: {Error}.",
                toggleOverlay.FormatDisplay(),
                Marshal.GetLastWin32Error());
        }

        if (!second)
        {
            _logger.LogWarning(
                "Failed to register {Hotkey} overlay lock hotkey. Win32 error: {Error}.",
                toggleLock.FormatDisplay(),
                Marshal.GetLastWin32Error());
        }
    }

    private void UnregisterHotkeys()
    {
        if (!_hotkeysRegistered || !IsHandleCreated)
        {
            _hotkeysRegistered = false;
            LastHotkeyRegistrationResult = (false, false);
            return;
        }

        UnregisterHotKey(Handle, HotkeyToggleVisibleId);
        UnregisterHotKey(Handle, HotkeyToggleClickThroughId);
        _hotkeysRegistered = false;
        LastHotkeyRegistrationResult = (false, false);
    }

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == WmHotkey)
        {
            HandleHotkey(m.WParam.ToInt32());
        }

        base.WndProc(ref m);
    }

    private void HandleHotkey(int id)
    {
        switch (id)
        {
            case HotkeyToggleVisibleId:
                Visible = !Visible;
                break;
            case HotkeyToggleClickThroughId:
                SetClickThrough(!IsClickThrough);
                break;
            default:
                _logger.LogDebug("Received unknown hotkey id {HotkeyId}.", id);
                break;
        }
    }
}
#pragma warning restore CA1848
