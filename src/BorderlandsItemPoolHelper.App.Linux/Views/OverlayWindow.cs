using System;
using System.Collections.Generic;
using System.Globalization;
using System.Threading;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using Avalonia.VisualTree;
using BorderlandsItemPoolHelper.App.Linux.Wayland;
using BorderlandsItemPoolHelper.Core;
using Microsoft.Extensions.Logging;

namespace BorderlandsItemPoolHelper.App.Linux.Views;

public sealed record LinuxOverlayRow(
    int ItemId,
    int EnemyId,
    string ItemName,
    Rarity Rarity,
    string EnemyDisplay,
    string ChanceDisplay,
    int Kills50,
    int Kills90,
    bool IsInCurrentLocation);

public sealed class OverlayWindow : Window
{
    private const int OverlayWidth = 460;
    private const int OverlayHeight = 520;
    private const int DefaultMargin = 24;

    // Translucent ECHO-net hologram brushes (premultiplied ARGB8888 on Wayland & transparent X11).
    private static readonly IBrush PanelBackground = new SolidColorBrush(Color.Parse("#A6183242"));
    private static readonly IBrush PanelBorder = new SolidColorBrush(Color.Parse("#D90B161E"));
    private static readonly IBrush BevelBorder = new SolidColorBrush(Color.Parse("#CC63C5E8"));
    private static readonly IBrush HeaderRailBg = new SolidColorBrush(Color.Parse("#C4122633"));
    private static readonly IBrush RowHighlightBg = new SolidColorBrush(Color.Parse("#BD1E3D50"));
    private static readonly IBrush OffMapRowBg = new SolidColorBrush(Color.Parse("#8C122633"));
    private static readonly IBrush YellowActive = new SolidColorBrush(Color.Parse("#FFCC00"));
    private static readonly IBrush YellowInactive = new SolidColorBrush(Color.Parse("#D4BC19"));
    private static readonly IBrush DeepText = new SolidColorBrush(Color.Parse("#101820"));
    private static readonly IBrush CyanText = new SolidColorBrush(Color.Parse("#63C5E8"));
    private static readonly IBrush MutedCyan = new SolidColorBrush(Color.Parse("#B8D8E8"));

    private readonly IDropRepository _repository;
    private readonly ILocationProvider _locationProvider;
    private readonly LinuxOverlaySettingsStore _settingsStore;
    private readonly ILogger<OverlayWindow> _logger;
    private readonly TextBlock _headerText;
    private readonly TextBlock _lockBadge;
    private readonly TextBlock _locationText;
    private readonly StackPanel _rowsHost;
    private readonly Control _rootLayout;
    private readonly WaylandLayerShellSurface? _layerShell;
    private readonly byte[] _frameBuffer = new byte[OverlayWidth * OverlayHeight * 4];

    private bool _overlayVisible = true;

    public OverlayWindow(
        IDropRepository repository,
        ILocationProvider locationProvider,
        LinuxOverlaySettingsStore settingsStore,
        ILogger<OverlayWindow> logger)
    {
        _repository = repository ?? throw new ArgumentNullException(nameof(repository));
        _locationProvider = locationProvider ?? throw new ArgumentNullException(nameof(locationProvider));
        _settingsStore = settingsStore ?? throw new ArgumentNullException(nameof(settingsStore));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));

        CurrentMapCode = _locationProvider.CurrentMapCode;

        Title = "ECHO-net Overlay";
        SystemDecorations = SystemDecorations.None;
        CanResize = false;
        Topmost = true;
        Width = OverlayWidth;
        Height = OverlayHeight;
        Opacity = LinuxOverlaySettings.ClampOpacity(_settingsStore.Current.Opacity);
        Background = Brushes.Transparent;
        TransparencyLevelHint = [WindowTransparencyLevel.Transparent];

        _headerText = CreateHeaderText();
        _lockBadge = CreateBadgeText();
        _locationText = CreateLocationText(CurrentMapCode, _locationProvider.Status);
        _rowsHost = new StackPanel { Orientation = Orientation.Vertical, Spacing = 0 };
        _rootLayout = BuildLayout();
        Content = _rootLayout;

        _layerShell = WaylandLayerShellSurface.TryCreate(
            OverlayWidth,
            OverlayHeight,
            OverlayCorner.TopRight,
            DefaultMargin,
            clickThrough: true,
            _logger);

        _locationProvider.LocationChanged += OnLocationChanged;
        _locationProvider.StatusChanged += OnStatusChanged;
        _settingsStore.SettingsChanged += OnOverlaySettingsChanged;

        SetClickThrough(true);
    }

    public bool IsWaylandLayerShellActive => _layerShell is not null;

    public string BackendDescription => _layerShell is not null
        ? "Wayland zwlr_layer_shell_v1 (OVERLAY)"
        : "X11/XWayland EWMH Fallback";

    public OverlayCorner CurrentCorner => _layerShell?.Corner ?? OverlayCorner.TopRight;

    public bool IsClickThrough { get; private set; } = true;

    public string? CurrentMapCode { get; private set; }

    public event EventHandler<bool>? ClickThroughChanged;

    public void SetOverlayVisible(bool visible)
    {
        _overlayVisible = visible;
        if (_layerShell is not null)
        {
            _layerShell.SetVisible(visible);
            if (visible)
            {
                PresentToLayerShell();
            }

            return;
        }

        if (visible && !IsVisible)
        {
            Show();
            WaylandOverlayInterop.ConfigureOverlayWindow(this, IsClickThrough, _logger);
        }
        else if (!visible && IsVisible)
        {
            Hide();
        }
    }

    public OverlayCorner CycleCorner()
    {
        OverlayCorner next = CurrentCorner switch
        {
            OverlayCorner.TopRight => OverlayCorner.TopLeft,
            OverlayCorner.TopLeft => OverlayCorner.BottomLeft,
            OverlayCorner.BottomLeft => OverlayCorner.BottomRight,
            _ => OverlayCorner.TopRight,
        };

        if (_layerShell is not null)
        {
            _layerShell.SetCorner(next, DefaultMargin);
            PresentToLayerShell();
        }

        return next;
    }

    public void SetClickThrough(bool enabled)
    {
        IsClickThrough = enabled;

        if (_layerShell is not null)
        {
            _layerShell.SetClickThrough(enabled);
        }
        else
        {
            WaylandOverlayInterop.ConfigureOverlayWindow(this, enabled, _logger);
        }

        string lockKey = _settingsStore.Current.ToggleLockHotkey.FormatDisplay().ToUpperInvariant();
        _lockBadge.Text = enabled ? "LOCK" : "DRAG";
        _lockBadge.Background = enabled ? YellowActive : YellowInactive;
        _headerText.Text = enabled ? "[LOCKED]" : $"[DRAG — {lockKey}]";
        Cursor = enabled ? new Cursor(StandardCursorType.Arrow) : new Cursor(StandardCursorType.SizeAll);

#pragma warning disable CA1848
        _logger.LogInformation(
            "Overlay SetClickThrough: enabled={Enabled}, backend={Backend}, visible={Visible}",
            enabled,
            BackendDescription,
            _overlayVisible);
#pragma warning restore CA1848

        if (_layerShell is not null && _overlayVisible)
        {
            PresentToLayerShell();
        }

        ClickThroughChanged?.Invoke(this, enabled);
    }

    public void CloseOverlay()
    {
        _settingsStore.SettingsChanged -= OnOverlaySettingsChanged;
        _layerShell?.Dispose();
        if (IsVisible)
        {
            Close();
        }
        else
        {
            _locationProvider.LocationChanged -= OnLocationChanged;
            _locationProvider.StatusChanged -= OnStatusChanged;
        }
    }

    public static void ApplyOpacityToBgraBuffer(Span<byte> bgra, double opacity)
    {
        double clamped = LinuxOverlaySettings.ClampOpacity(opacity);
        if (clamped >= 0.999)
        {
            return;
        }

        for (int i = 0; i < bgra.Length; i++)
        {
            bgra[i] = (byte)Math.Clamp((int)Math.Round(bgra[i] * clamped), 0, 255);
        }
    }

    private void OnOverlaySettingsChanged(object? sender, LinuxOverlaySettings settings)
    {
        Dispatcher.UIThread.Post(() =>
        {
            double opacity = LinuxOverlaySettings.ClampOpacity(settings.Opacity);
            Opacity = opacity;
            string lockKey = settings.ToggleLockHotkey.FormatDisplay().ToUpperInvariant();
            _headerText.Text = IsClickThrough ? "[LOCKED]" : $"[DRAG — {lockKey}]";
            if (_layerShell is not null && _overlayVisible)
            {
                PresentToLayerShell();
            }
        });
    }

    public async Task RefreshAsync(CancellationToken ct)
    {
        string? mapCode = (_locationProvider.CurrentMapCode ?? CurrentMapCode)?.Trim();
        IReadOnlyList<DropEntry> huntDrops = await _repository.GetActiveHuntDropsAsync(ct).ConfigureAwait(false);
        IReadOnlyList<DropEntry> mapDrops = Array.Empty<DropEntry>();
        if (!string.IsNullOrEmpty(mapCode))
        {
            mapDrops = await _repository
                .GetDropsForMapAsync(mapCode, Rarity.Legendary, ct)
                .ConfigureAwait(false);
        }

        IReadOnlyList<LinuxOverlayRow> combined = BuildRows(huntDrops, mapDrops, mapCode);

        string sample = combined.Count == 0
            ? "<none>"
            : string.Join(
                ", ",
                FormatSampleRows(combined));

#pragma warning disable CA1848
        _logger.LogInformation(
            "Overlay RefreshAsync: mapCode='{MapCode}', mapDrops={MapDrops}, huntDrops={HuntDrops}, combined={Combined}, sample=[{Sample}], visible={Visible}, layerShell={LayerShell}",
            mapCode ?? "<none>",
            mapDrops.Count,
            huntDrops.Count,
            combined.Count,
            sample,
            _overlayVisible,
            _layerShell is not null);
#pragma warning restore CA1848

        await Dispatcher.UIThread.InvokeAsync(() =>
        {
            CurrentMapCode = mapCode;
            _locationText.Text = !string.IsNullOrEmpty(mapCode)
                ? $"MAP: {mapCode} ({mapDrops.Count} map, {huntDrops.Count} hunt)"
                : huntDrops.Count > 0
                    ? $"HUNT LIST ({huntDrops.Count} items)"
                    : $"HOOK: {_locationProvider.Status}";

            // Rebuild direct StackPanel children so offscreen RenderTargetBitmap renders every row
            // without requiring an active TemplatedControl / ItemsPresenter / ScrollViewer visual root.
            _rowsHost.Children.Clear();
            if (combined.Count == 0)
            {
                _rowsHost.Children.Add(BuildEmptyStateView());
            }
            else
            {
                foreach (LinuxOverlayRow row in combined)
                {
                    _rowsHost.Children.Add(BuildRowView(row));
                }
            }

            if (_layerShell is not null && _overlayVisible)
            {
                PresentToLayerShell();
            }
        });
    }

    public static IReadOnlyList<LinuxOverlayRow> BuildRows(
        IReadOnlyList<DropEntry> huntDrops,
        IReadOnlyList<DropEntry> mapDrops,
        string? currentMapCode)
    {
        var seen = new HashSet<(int, int)>();
        var boldRows = new List<LinuxOverlayRow>(mapDrops.Count);
        var normalRows = new List<LinuxOverlayRow>(huntDrops.Count);

        foreach (DropEntry entry in mapDrops)
        {
            if (seen.Add((entry.ItemId, entry.EnemyId)))
            {
                boldRows.Add(ToRow(entry, isInCurrentLocation: true));
            }
        }

        foreach (DropEntry entry in huntDrops)
        {
            if (!seen.Add((entry.ItemId, entry.EnemyId)))
            {
                continue;
            }

            bool inCurrentMap = !string.IsNullOrEmpty(currentMapCode)
                && string.Equals(entry.MapCode, currentMapCode, StringComparison.OrdinalIgnoreCase);

            if (inCurrentMap)
            {
                boldRows.Add(ToRow(entry, isInCurrentLocation: true));
            }
            else
            {
                normalRows.Add(ToRow(entry, isInCurrentLocation: false));
            }
        }

        var result = new List<LinuxOverlayRow>(boldRows.Count + normalRows.Count);
        result.AddRange(boldRows);
        result.AddRange(normalRows);
        return result;
    }

    protected override void OnClosed(EventArgs e)
    {
        _settingsStore.SettingsChanged -= OnOverlaySettingsChanged;
        _locationProvider.LocationChanged -= OnLocationChanged;
        _locationProvider.StatusChanged -= OnStatusChanged;
        _layerShell?.Dispose();
        base.OnClosed(e);
    }

    private void PresentToLayerShell()
    {
        if (_layerShell is null || !_overlayVisible)
        {
            return;
        }

        try
        {
            var pixelSize = new PixelSize(OverlayWidth, OverlayHeight);
            var size = new Size(OverlayWidth, OverlayHeight);
            InvalidateSubtree(_rootLayout);
            _rootLayout.Measure(size);
            _rootLayout.Arrange(new Rect(size));
            _rootLayout.UpdateLayout();

            using var rtb = new RenderTargetBitmap(pixelSize, new Vector(96, 96));
            rtb.Render(_rootLayout);

            unsafe
            {
                fixed (byte* ptr = _frameBuffer)
                {
                    rtb.CopyPixels(new PixelRect(pixelSize), (nint)ptr, _frameBuffer.Length, OverlayWidth * 4);
                }
            }

            ApplyOpacityToBgraBuffer(_frameBuffer, _settingsStore.Current.Opacity);
            int nonZeroAlphaPixels = CountNonZeroAlphaPixels(_frameBuffer);
            bool presented = _layerShell.PresentBgraFrame(_frameBuffer, OverlayWidth, OverlayHeight);
#pragma warning disable CA1848
            _logger.LogInformation(
                "Overlay PresentToLayerShell: rowsHostChildren={Children}, rowsHostBounds={Bounds}, nonZeroAlphaPixels={NonZero}/{Total}, presented={Presented}, map='{Map}', clickThrough={ClickThrough}",
                _rowsHost.Children.Count,
                _rowsHost.Bounds,
                nonZeroAlphaPixels,
                OverlayWidth * OverlayHeight,
                presented,
                CurrentMapCode ?? "<none>",
                IsClickThrough);
#pragma warning restore CA1848
        }
        catch (Exception ex)
        {
#pragma warning disable CA1848
            _logger.LogWarning(ex, "Wayland layer-shell frame presentation failed.");
#pragma warning restore CA1848
        }
    }

    private static LinuxOverlayRow ToRow(DropEntry entry, bool isInCurrentLocation)
    {
        string enemyDisplay = isInCurrentLocation
            ? entry.EnemyName
            : $"{entry.EnemyName} ({entry.LocationName})";

        return new LinuxOverlayRow(
            entry.ItemId,
            entry.EnemyId,
            entry.ItemName,
            entry.Rarity,
            enemyDisplay,
            FormatChance(entry),
            DropMath.KillsForConfidence(entry.ItemDropChance, 0.5),
            DropMath.KillsForConfidence(entry.ItemDropChance, 0.9),
            isInCurrentLocation);
    }

    internal static string FormatChance(DropEntry entry)
    {
        string pct = (entry.ItemDropChance * 100m).ToString("0.##", CultureInfo.InvariantCulture) + "%";
        return entry.Verification == Verification.Unverified ? pct + " ~?" : pct;
    }

    private Control BuildLayout()
    {
        Control rail = BuildRail();
        Control mainPanel = BuildMainPanel();

        var grid = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("42,*"),
        };
        Grid.SetColumn(rail, 0);
        Grid.SetColumn(mainPanel, 1);
        grid.Children.Add(rail);
        grid.Children.Add(mainPanel);

        var bevel = new Border
        {
            BorderBrush = BevelBorder,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(4),
            Padding = new Thickness(4),
            Child = grid,
        };

        return new Border
        {
            Background = new LinearGradientBrush
            {
                StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative),
                EndPoint = new RelativePoint(0, 1, RelativeUnit.Relative),
                GradientStops =
                {
                    new GradientStop(Color.Parse("#B03887A4"), 0),
                    new GradientStop(Color.Parse("#B035657E"), 1),
                },
            },
            BorderBrush = PanelBorder,
            BorderThickness = new Thickness(2),
            CornerRadius = new CornerRadius(6),
            Padding = new Thickness(4),
            Child = bevel,
        };
    }

    private Control BuildRail()
    {
        var top = new TextBlock
        {
            Text = "BL2",
            Foreground = DeepText,
            Background = YellowActive,
            FontWeight = FontWeight.Bold,
            FontSize = 11,
            Padding = new Thickness(3, 2),
            HorizontalAlignment = HorizontalAlignment.Stretch,
            TextAlignment = TextAlignment.Center,
        };

        var stack = new StackPanel
        {
            Spacing = 6,
            VerticalAlignment = VerticalAlignment.Stretch,
        };
        stack.Children.Add(top);
        stack.Children.Add(_lockBadge);

        return new Border
        {
            Background = HeaderRailBg,
            BorderBrush = BevelBorder,
            BorderThickness = new Thickness(0, 0, 1, 0),
            CornerRadius = new CornerRadius(3, 0, 0, 3),
            Padding = new Thickness(3, 6),
            Child = stack,
        };
    }

    private Control BuildMainPanel()
    {
        var topBar = new Border
        {
            Background = HeaderRailBg,
            BorderBrush = BevelBorder,
            BorderThickness = new Thickness(0, 0, 0, 1),
            Padding = new Thickness(6, 5),
            Child = new DockPanel
            {
                Children =
                {
                    _headerText,
                    _locationText,
                },
            },
        };
        DockPanel.SetDock(_headerText, Dock.Left);
        topBar.PointerPressed += OnHeaderPointerPressed;

        Control columnHeaders = BuildColumnHeaderRow();

        var rowsContainer = new Border
        {
            Background = PanelBackground,
            ClipToBounds = true,
            Child = _rowsHost,
        };

        var dock = new DockPanel { Background = Brushes.Transparent };
        DockPanel.SetDock(topBar, Dock.Top);
        DockPanel.SetDock(columnHeaders, Dock.Top);
        dock.Children.Add(topBar);
        dock.Children.Add(columnHeaders);
        dock.Children.Add(rowsContainer);
        return dock;
    }

    private static Control BuildColumnHeaderRow()
    {
        var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("*,116,56,34,34") };
        string[] labels = ["ITEM", "ENEMY", "CHANCE", "50%", "90%"];
        for (int i = 0; i < labels.Length; i++)
        {
            var tb = new TextBlock
            {
                Text = labels[i],
                Foreground = CyanText,
                FontWeight = FontWeight.Bold,
                FontSize = 10,
                HorizontalAlignment = i < 2 ? HorizontalAlignment.Left : HorizontalAlignment.Right,
            };
            Grid.SetColumn(tb, i);
            grid.Children.Add(tb);
        }

        return new Border
        {
            Background = HeaderRailBg,
            BorderBrush = PanelBorder,
            BorderThickness = new Thickness(0, 0, 0, 1),
            Padding = new Thickness(6, 3),
            Child = grid,
        };
    }

    private static Control BuildEmptyStateView() => new TextBlock
    {
        Text = "No Legendary+ drops on this map. Check items in Hunt list.",
        Foreground = MutedCyan,
        FontSize = 10,
        FontStyle = FontStyle.Italic,
        TextWrapping = TextWrapping.Wrap,
        Margin = new Thickness(8, 10),
    };

    private void OnHeaderPointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (IsClickThrough || _layerShell is not null)
        {
            return;
        }

        try
        {
            BeginMoveDrag(e);
        }
        catch (InvalidOperationException ex)
        {
#pragma warning disable CA1848
            _logger.LogWarning(ex, "Unable to begin overlay move drag.");
#pragma warning restore CA1848
        }
    }

    private static TextBlock CreateHeaderText() => new()
    {
        Text = "[LOCKED]",
        Foreground = YellowActive,
        FontWeight = FontWeight.Bold,
        FontSize = 11,
        Margin = new Thickness(0, 0, 8, 0),
    };

    private static TextBlock CreateLocationText(string? mapCode, GameHookStatus status) => new()
    {
        Text = string.IsNullOrEmpty(mapCode) ? $"HOOK: {status}" : $"MAP: {mapCode}",
        Foreground = CyanText,
        FontWeight = FontWeight.SemiBold,
        FontSize = 11,
        TextTrimming = TextTrimming.CharacterEllipsis,
    };

    private static TextBlock CreateBadgeText() => new()
    {
        Text = "LOCK",
        Foreground = DeepText,
        Background = YellowActive,
        FontWeight = FontWeight.Bold,
        FontSize = 9,
        Padding = new Thickness(2, 2),
        HorizontalAlignment = HorizontalAlignment.Stretch,
        TextAlignment = TextAlignment.Center,
    };

    private static Control BuildRowView(LinuxOverlayRow row)
    {
        FontWeight weight = row.IsInCurrentLocation ? FontWeight.Bold : FontWeight.Normal;
        var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("*,116,56,34,34") };

        AddCell(grid, 0, row.ItemName, new SolidColorBrush(RarityColor(row.Rarity)), weight, HorizontalAlignment.Left);
        AddCell(grid, 1, row.EnemyDisplay, CyanText, weight, HorizontalAlignment.Left);
        AddCell(grid, 2, row.ChanceDisplay, MutedCyan, weight, HorizontalAlignment.Right);
        AddCell(grid, 3, row.Kills50.ToString(CultureInfo.InvariantCulture), MutedCyan, weight, HorizontalAlignment.Right);
        AddCell(grid, 4, row.Kills90.ToString(CultureInfo.InvariantCulture), MutedCyan, weight, HorizontalAlignment.Right);

        return new Border
        {
            Background = row.IsInCurrentLocation ? RowHighlightBg : OffMapRowBg,
            BorderBrush = PanelBorder,
            BorderThickness = new Thickness(0, 0, 0, 1),
            Padding = new Thickness(6, 3),
            Child = grid,
        };
    }

    private static void AddCell(
        Grid grid,
        int column,
        string text,
        IBrush foreground,
        FontWeight weight,
        HorizontalAlignment alignment)
    {
        var tb = new TextBlock
        {
            Text = text,
            Foreground = foreground,
            FontWeight = weight,
            FontSize = 10,
            HorizontalAlignment = alignment,
            VerticalAlignment = VerticalAlignment.Center,
            TextTrimming = TextTrimming.CharacterEllipsis,
            Margin = column < 4 ? new Thickness(0, 0, 4, 0) : default,
        };
        Grid.SetColumn(tb, column);
        grid.Children.Add(tb);
    }

    internal static Color RarityColor(Rarity rarity) => rarity switch
    {
        Rarity.Common => Color.Parse("#FFFFFF"),
        Rarity.Uncommon => Color.Parse("#1EFF00"),
        Rarity.Rare => Color.Parse("#00C4FF"),
        Rarity.Epic => Color.Parse("#B300FF"),
        Rarity.ETech => Color.Parse("#FF66CC"),
        Rarity.Unique => Color.Parse("#3399FF"),
        Rarity.Legendary => Color.Parse("#FF9900"),
        Rarity.Seraph => Color.Parse("#FF4DA6"),
        Rarity.Pearlescent => Color.Parse("#33CCFF"),
        Rarity.Effervescent => Color.Parse("#40E0D0"),
        _ => Color.Parse("#FFFFFF"),
    };

    private static void InvalidateSubtree(Visual visual)
    {
        if (visual is Layoutable layoutable)
        {
            layoutable.InvalidateMeasure();
            layoutable.InvalidateArrange();
        }

        visual.InvalidateVisual();
        foreach (Visual child in visual.GetVisualChildren())
        {
            InvalidateSubtree(child);
        }
    }

    private static int CountNonZeroAlphaPixels(byte[] bgra)
    {
        int count = 0;
        for (int i = 3; i < bgra.Length; i += 4)
        {
            if (bgra[i] != 0)
            {
                count++;
            }
        }

        return count;
    }

    private static IEnumerable<string> FormatSampleRows(IReadOnlyList<LinuxOverlayRow> rows)
    {
        int limit = Math.Min(rows.Count, 3);
        for (int i = 0; i < limit; i++)
        {
            LinuxOverlayRow row = rows[i];
            yield return $"{row.ItemName} ({(row.IsInCurrentLocation ? "MAP/BOLD" : "HUNT")})";
        }
    }

    private void OnLocationChanged(object? sender, GameLocation location)
    {
#pragma warning disable CA1848
        _logger.LogInformation("Overlay OnLocationChanged: '{Prev}' -> '{Next}'.", CurrentMapCode ?? "<none>", location.MapCode);
#pragma warning restore CA1848
        CurrentMapCode = location.MapCode;
        _ = RefreshSafeAsync();
    }

    private void OnStatusChanged(object? sender, GameHookStatus status)
    {
#pragma warning disable CA1848
        _logger.LogInformation("Overlay OnStatusChanged: status={Status}, currentMap='{Map}'.", status, CurrentMapCode ?? "<none>");
#pragma warning restore CA1848
        if (status is GameHookStatus.ProcessExited or GameHookStatus.WaitingForProcess)
        {
            CurrentMapCode = null;
        }

        _ = RefreshSafeAsync();
    }

    private async Task RefreshSafeAsync()
    {
        try
        {
            using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(10));
            await RefreshAsync(cts.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
#pragma warning disable CA1848
            _logger.LogDebug("Overlay refresh was canceled.");
#pragma warning restore CA1848
        }
        catch (Exception ex)
        {
#pragma warning disable CA1848
            _logger.LogError(ex, "Overlay refresh failed.");
#pragma warning restore CA1848
        }
    }
}
