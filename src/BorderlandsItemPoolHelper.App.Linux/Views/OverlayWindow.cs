using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Threading;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Templates;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using BorderlandsItemPoolHelper.App.Linux.Wayland;
using BorderlandsItemPoolHelper.Core;
using Microsoft.Extensions.Logging;

namespace BorderlandsItemPoolHelper.App.Linux.Views;

public sealed record LinuxOverlayRow(
    int ItemId,
    int EnemyId,
    string ItemName,
    Rarity Rarity,
    string EnemyName,
    string ChanceDisplay,
    int Kills50,
    int Kills90,
    bool IsInCurrentLocation);

public sealed class OverlayWindow : Window
{
    private const int OverlayWidth = 420;
    private const int OverlayHeight = 540;
    private const int DefaultMargin = 24;

    private static readonly IBrush PanelBackground = new SolidColorBrush(Color.Parse("#183242"));
    private static readonly IBrush PanelBorder = new SolidColorBrush(Color.Parse("#0B161E"));
    private static readonly IBrush BevelBorder = new SolidColorBrush(Color.Parse("#63C5E8"));
    private static readonly IBrush YellowActive = new SolidColorBrush(Color.Parse("#FFCC00"));
    private static readonly IBrush YellowInactive = new SolidColorBrush(Color.Parse("#D4BC19"));
    private static readonly IBrush DeepText = new SolidColorBrush(Color.Parse("#101820"));

    private readonly IDropRepository _repository;
    private readonly ILocationProvider _locationProvider;
    private readonly ILogger<OverlayWindow> _logger;
    private readonly TextBlock _headerText;
    private readonly TextBlock _lockBadge;
    private readonly TextBlock _locationText;
    private readonly ItemsControl _itemsControl;
    private readonly Control _rootLayout;
    private readonly ObservableCollection<LinuxOverlayRow> _rows = new();
    private readonly WaylandLayerShellSurface? _layerShell;
    private readonly byte[] _frameBuffer = new byte[OverlayWidth * OverlayHeight * 4];

    private bool _overlayVisible = true;

    public OverlayWindow(
        IDropRepository repository,
        ILocationProvider locationProvider,
        ILogger<OverlayWindow> logger)
    {
        _repository = repository ?? throw new ArgumentNullException(nameof(repository));
        _locationProvider = locationProvider ?? throw new ArgumentNullException(nameof(locationProvider));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));

        Title = "ECHO-net Overlay";
        SystemDecorations = SystemDecorations.None;
        CanResize = false;
        Topmost = true;
        Width = OverlayWidth;
        Height = OverlayHeight;
        TransparencyLevelHint = [WindowTransparencyLevel.Transparent];

        _headerText = CreateHeaderText();
        _lockBadge = CreateBadgeText();
        _locationText = CreateLocationText();
        _itemsControl = CreateItemsControl();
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

        _lockBadge.Text = enabled ? "LOCK" : "DRAG";
        _lockBadge.Background = enabled ? YellowActive : YellowInactive;
        _headerText.Text = enabled ? "[LOCKED]" : "[DRAG]";
        Cursor = enabled ? new Cursor(StandardCursorType.Arrow) : new Cursor(StandardCursorType.SizeAll);

        if (_layerShell is not null)
        {
            PresentToLayerShell();
        }

        ClickThroughChanged?.Invoke(this, enabled);
    }

    public void CloseOverlay()
    {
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

    public async Task RefreshAsync(CancellationToken ct)
    {
        IReadOnlyList<DropEntry> huntDrops = await _repository.GetActiveHuntDropsAsync(ct).ConfigureAwait(false);
        IReadOnlyList<DropEntry> mapDrops = Array.Empty<DropEntry>();
        if (!string.IsNullOrEmpty(CurrentMapCode))
        {
            mapDrops = await _repository
                .GetDropsForMapAsync(CurrentMapCode, Rarity.Legendary, ct)
                .ConfigureAwait(false);
        }

        IReadOnlyList<LinuxOverlayRow> combined = BuildRows(huntDrops, mapDrops);

        await Dispatcher.UIThread.InvokeAsync(() =>
        {
            _rows.Clear();
            foreach (LinuxOverlayRow row in combined)
            {
                _rows.Add(row);
            }

            if (_layerShell is not null && _overlayVisible)
            {
                PresentToLayerShell();
            }
        });
    }

    protected override void OnClosed(EventArgs e)
    {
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
            _rootLayout.Measure(size);
            _rootLayout.Arrange(new Rect(size));

            using var rtb = new RenderTargetBitmap(pixelSize, new Vector(96, 96));
            rtb.Render(_rootLayout);

            unsafe
            {
                fixed (byte* ptr = _frameBuffer)
                {
                    rtb.CopyPixels(new PixelRect(pixelSize), (nint)ptr, _frameBuffer.Length, OverlayWidth * 4);
                }
            }

            _layerShell.PresentBgraFrame(_frameBuffer, OverlayWidth, OverlayHeight);
        }
        catch (Exception ex)
        {
#pragma warning disable CA1848
            _logger.LogWarning(ex, "Wayland layer-shell frame presentation failed.");
#pragma warning restore CA1848
        }
    }

    private static IReadOnlyList<LinuxOverlayRow> BuildRows(
        IReadOnlyList<DropEntry> huntDrops,
        IReadOnlyList<DropEntry> mapDrops)
    {
        var currentMap = new HashSet<(int, int)>();
        var result = new List<LinuxOverlayRow>(huntDrops.Count + mapDrops.Count);

        foreach (DropEntry entry in mapDrops)
        {
            currentMap.Add((entry.ItemId, entry.EnemyId));
            result.Add(ToRow(entry, isInCurrentLocation: true));
        }

        foreach (DropEntry entry in huntDrops)
        {
            if (currentMap.Contains((entry.ItemId, entry.EnemyId)))
            {
                continue;
            }

            result.Add(ToRow(entry, isInCurrentLocation: false));
        }

        return result;
    }

    private static LinuxOverlayRow ToRow(DropEntry entry, bool isInCurrentLocation)
    {
        string baseChance = FormatChance(entry);
        string chanceDisplay = isInCurrentLocation
            ? baseChance
            : $"(Go to: {entry.LocationName}) {baseChance}";

        return new LinuxOverlayRow(
            entry.ItemId,
            entry.EnemyId,
            entry.ItemName,
            entry.Rarity,
            entry.EnemyName,
            chanceDisplay,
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
            ColumnDefinitions = new ColumnDefinitions("48,*"),
        };
        Grid.SetColumn(rail, 0);
        Grid.SetColumn(mainPanel, 1);
        grid.Children.Add(rail);
        grid.Children.Add(mainPanel);

        return new Border
        {
            Background = new LinearGradientBrush
            {
                StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative),
                EndPoint = new RelativePoint(0, 1, RelativeUnit.Relative),
                GradientStops =
                {
                    new GradientStop(Color.Parse("#3887A4"), 0),
                    new GradientStop(Color.Parse("#35657E"), 1),
                },
            },
            BorderBrush = PanelBorder,
            BorderThickness = new Thickness(2),
            CornerRadius = new CornerRadius(6),
            Padding = new Thickness(8),
            Child = grid,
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
            FontSize = 12,
            Padding = new Thickness(4, 2),
            HorizontalAlignment = HorizontalAlignment.Center,
            TextAlignment = TextAlignment.Center,
        };

        var stack = new StackPanel
        {
            Spacing = 8,
            VerticalAlignment = VerticalAlignment.Stretch,
        };
        stack.Children.Add(top);
        stack.Children.Add(new Border { Height = 4 });
        stack.Children.Add(_lockBadge);

        return new Border
        {
            Background = new SolidColorBrush(Color.Parse("#122633")),
            CornerRadius = new CornerRadius(4),
            Padding = new Thickness(4, 8),
            Child = stack,
        };
    }

    private Control BuildMainPanel()
    {
        var header = new Border
        {
            Background = PanelBackground,
            BorderBrush = BevelBorder,
            BorderThickness = new Thickness(0, 0, 0, 1),
            Padding = new Thickness(6),
            Child = new StackPanel
            {
                Spacing = 2,
                Children =
                {
                    _headerText,
                    _locationText,
                },
            },
        };

        header.PointerPressed += OnHeaderPointerPressed;

        var scroll = new ScrollViewer
        {
            Content = _itemsControl,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            Margin = new Thickness(0, 6, 0, 0),
        };

        var dock = new DockPanel();
        DockPanel.SetDock(header, Dock.Top);
        dock.Children.Add(header);
        dock.Children.Add(scroll);
        return dock;
    }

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
        FontSize = 13,
    };

    private static TextBlock CreateLocationText() => new()
    {
        Text = "ECHO-net idle (waiting for Proton BL2)",
        Foreground = new SolidColorBrush(Color.Parse("#63C5E8")),
        FontSize = 11,
    };

    private static TextBlock CreateBadgeText() => new()
    {
        Text = "LOCK",
        Foreground = DeepText,
        Background = YellowActive,
        FontWeight = FontWeight.Bold,
        FontSize = 10,
        Padding = new Thickness(2, 1),
        TextAlignment = TextAlignment.Center,
    };

    private ItemsControl CreateItemsControl() => new()
    {
        ItemsSource = _rows,
        ItemTemplate = new FuncDataTemplate<LinuxOverlayRow>((row, _) => BuildRowView(row)),
    };

    private static Control BuildRowView(LinuxOverlayRow? row)
    {
        if (row is null)
        {
            return new Panel();
        }

        FontWeight weight = row.IsInCurrentLocation ? FontWeight.Bold : FontWeight.Normal;
        var rarityBrush = new SolidColorBrush(RarityColor(row.Rarity));

        var content = new StackPanel { Spacing = 1 };
        content.Children.Add(new TextBlock
        {
            Text = row.ItemName,
            Foreground = rarityBrush,
            FontWeight = weight,
            FontSize = 12,
        });
        content.Children.Add(new TextBlock
        {
            Text = row.EnemyName,
            Foreground = new SolidColorBrush(Color.Parse("#63C5E8")),
            FontWeight = weight,
            FontSize = 11,
        });
        content.Children.Add(new TextBlock
        {
            Text = row.ChanceDisplay,
            Foreground = new SolidColorBrush(Color.Parse("#B8D8E8")),
            FontSize = 10,
        });
        content.Children.Add(new TextBlock
        {
            Text = $"50%: {row.Kills50} kills   90%: {row.Kills90} kills",
            Foreground = new SolidColorBrush(Color.Parse("#7FA9BD")),
            FontSize = 10,
        });

        return new Border
        {
            Background = new SolidColorBrush(Color.Parse(row.IsInCurrentLocation ? "#1E3D50" : "#122633")),
            BorderBrush = PanelBorder,
            BorderThickness = new Thickness(0, 0, 0, 1),
            Padding = new Thickness(6, 4),
            Child = content,
        };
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

    private void OnLocationChanged(object? sender, GameLocation location)
    {
        CurrentMapCode = location.MapCode;
        UpdateLocationText();
        _ = RefreshSafeAsync();
    }

    private void OnStatusChanged(object? sender, GameHookStatus status)
    {
        Dispatcher.UIThread.Post(() =>
        {
            string map = string.IsNullOrEmpty(CurrentMapCode) ? status.ToString() : CurrentMapCode;
            _locationText.Text = $"MAP: {map}";
            if (_layerShell is not null && _overlayVisible)
            {
                PresentToLayerShell();
            }
        });
        _ = RefreshSafeAsync();
    }

    private void UpdateLocationText()
    {
        Dispatcher.UIThread.Post(() =>
        {
            string map = string.IsNullOrEmpty(CurrentMapCode) ? "unknown" : CurrentMapCode;
            _locationText.Text = $"MAP: {map}";
        });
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
