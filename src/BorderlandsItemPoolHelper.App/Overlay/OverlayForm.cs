using System;
using System.ComponentModel;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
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
    private const uint ModControl = 0x0002;
    private const uint ModShift = 0x0004;
    private const int HotkeyToggleVisibleId = 1;
    private const int HotkeyToggleClickThroughId = 2;
    private const int VkO = 0x4F;
    private const int VkL = 0x4C;

    private readonly OverlayViewModel _viewModel;
    private readonly ILocationProvider _locationProvider;
    private readonly ILogger<OverlayForm> _logger;

    private bool _hotkeysRegistered;

    [LibraryImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool RegisterHotKey(nint hWnd, int id, uint fsModifiers, uint vk);

    [LibraryImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool UnregisterHotKey(nint hWnd, int id);

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public bool IsClickThrough { get; private set; } = true;

    public OverlayForm(OverlayViewModel viewModel, ILocationProvider locationProvider, ILogger<OverlayForm> logger)
    {
        ArgumentNullException.ThrowIfNull(viewModel);
        ArgumentNullException.ThrowIfNull(locationProvider);
        ArgumentNullException.ThrowIfNull(logger);

        _viewModel = viewModel;
        _locationProvider = locationProvider;
        _logger = logger;

        InitializeComponent();
        ConfigureWindow();

        _viewModel.StateChanged += OnViewModelStateChanged;
        _locationProvider.LocationChanged += OnLocationChanged;
        _locationProvider.StatusChanged += OnStatusChanged;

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
        _headerLabel.Text = BuildHeaderText();
    }

    private void ConfigureWindow()
    {
        FormBorderStyle = FormBorderStyle.None;
        TopMost = true;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.Manual;
        Opacity = 0.85;
        Size = new Size(640, 260);
        Location = new Point(32, 32);
    }

    private string BuildHeaderText()
    {
        string suffix = IsClickThrough
            ? "[Click-Through] "
            : "[Draggable — Ctrl+Shift+L to lock] ";
        return suffix + _viewModel.HeaderText;
    }

    private void OnViewModelStateChanged(object? sender, EventArgs e)
    {
        if (IsDisposed)
        {
            return;
        }

        if (InvokeRequired)
        {
            BeginInvoke(new Action(BindState));
        }
        else
        {
            BindState();
        }
    }

    private void BindState()
    {
        _headerLabel.Text = BuildHeaderText();
        _gridControl.DataSource = _viewModel.Rows;
    }

    private void OnLocationChanged(object? sender, GameLocation location)
    {
        if (IsDisposed)
        {
            return;
        }

        ArgumentNullException.ThrowIfNull(location);
        if (InvokeRequired)
        {
            BeginInvoke(new Action(() => _ = RefreshMapSafeAsync(location.MapCode)));
        }
        else
        {
            _ = RefreshMapSafeAsync(location.MapCode);
        }
    }

    private void OnStatusChanged(object? sender, GameHookStatus status)
    {
        if (IsDisposed)
        {
            return;
        }

        if (InvokeRequired)
        {
            BeginInvoke(new Action(() => _viewModel.UpdateHookStatus(status)));
        }
        else
        {
            _viewModel.UpdateHookStatus(status);
        }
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

    private void OnGridViewRowStyle(object sender, RowStyleEventArgs e)
    {
        if (e.RowHandle < 0)
        {
            return;
        }

        if (_gridView.GetRow(e.RowHandle) is OverlayRow row)
        {
            if (row.Rarity == Rarity.Legendary)
            {
                e.Appearance.ForeColor = Color.DarkOrange;
            }

            if (row.IsHuntTarget)
            {
                e.Appearance.FontStyleDelta = FontStyle.Bold;
            }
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
        UnregisterHotkeys();
        base.OnFormClosing(e);
    }

    private void RegisterHotkeys()
    {
        if (_hotkeysRegistered || !IsHandleCreated)
        {
            return;
        }

        bool first = RegisterHotKey(Handle, HotkeyToggleVisibleId, ModControl | ModShift, VkO);
        bool second = RegisterHotKey(Handle, HotkeyToggleClickThroughId, ModControl | ModShift, VkL);
        _hotkeysRegistered = first || second;

        if (!first)
        {
            _logger.LogWarning("Failed to register Ctrl+Shift+O hotkey. Win32 error: {Error}.", Marshal.GetLastWin32Error());
        }

        if (!second)
        {
            _logger.LogWarning("Failed to register Ctrl+Shift+L hotkey. Win32 error: {Error}.", Marshal.GetLastWin32Error());
        }
    }

    private void UnregisterHotkeys()
    {
        if (!_hotkeysRegistered || !IsHandleCreated)
        {
            _hotkeysRegistered = false;
            return;
        }

        UnregisterHotKey(Handle, HotkeyToggleVisibleId);
        UnregisterHotKey(Handle, HotkeyToggleClickThroughId);
        _hotkeysRegistered = false;
    }

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == WmHotkey)
        {
            int id = m.WParam.ToInt32();
            HandleHotkey(id);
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

