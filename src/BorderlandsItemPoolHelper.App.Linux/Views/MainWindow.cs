using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Threading;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Templates;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using BorderlandsItemPoolHelper.App.Linux.Gpu;
using BorderlandsItemPoolHelper.App.Linux.Wayland;
using BorderlandsItemPoolHelper.Core;
using Microsoft.Extensions.Logging;

namespace BorderlandsItemPoolHelper.App.Linux.Views;

public sealed class MainWindow : Window
{
    private static readonly IBrush YellowActive = new SolidColorBrush(Color.Parse("#FFCC00"));
    private static readonly IBrush YellowInactive = new SolidColorBrush(Color.Parse("#D4BC19"));
    private static readonly IBrush DeepText = new SolidColorBrush(Color.Parse("#101820"));
    private static readonly IBrush PanelBackground = new SolidColorBrush(Color.Parse("#183242"));
    private static readonly IBrush PanelBorder = new SolidColorBrush(Color.Parse("#0B161E"));
    private static readonly IBrush BevelBorder = new SolidColorBrush(Color.Parse("#63C5E8"));

    private readonly IDropRepository _repository;
    private readonly ILocationProvider _locationProvider;
    private readonly OverlayWindow _overlayWindow;
    private readonly GpuProfile _gpuProfile;
    private readonly GpuPreference _gpuPreference;
    private readonly ILogger<MainWindow> _logger;

    private readonly ObservableCollection<MainDropRow> _rows = new();
    private readonly List<MainDropRow> _allRows = new();

    private readonly Button _overlayToggleButton;
    private readonly Button _lockToggleButton;
    private readonly Button _cornerButton;
    private readonly Button _legendaryOnlyButton;
    private readonly Button _refreshButton;
    private readonly TextBlock _hookStatus;
    private readonly TextBlock _mapStatus;
    private readonly TextBlock _countStatus;
    private readonly TextBox _searchBox;
    private readonly ItemsControl _itemsControl;

    private bool _overlayOn = true;
    private bool _legendaryOnly;

    public MainWindow(
        IDropRepository repository,
        ILocationProvider locationProvider,
        OverlayWindow overlayWindow,
        GpuProfile gpuProfile,
        GpuPreference gpuPreference,
        ILogger<MainWindow> logger)
    {
        _repository = repository ?? throw new ArgumentNullException(nameof(repository));
        _locationProvider = locationProvider ?? throw new ArgumentNullException(nameof(locationProvider));
        _overlayWindow = overlayWindow ?? throw new ArgumentNullException(nameof(overlayWindow));
        _gpuProfile = gpuProfile ?? throw new ArgumentNullException(nameof(gpuProfile));
        _gpuPreference = gpuPreference;
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));

        Title = "ECHO-net Loot Pools (Linux Proton)";
        Width = 1080;
        Height = 720;

        _overlayToggleButton = CreateYellowButton("OVERLAY: ON");
        _lockToggleButton = CreateYellowButton("UNLOCK OVERLAY");
        _cornerButton = CreateYellowButton($"CORNER: {_overlayWindow.CurrentCorner}");
        _legendaryOnlyButton = CreateYellowButton("LEGENDARY+ ONLY");
        _refreshButton = CreateYellowButton("REFRESH POOLS");
        _hookStatus = CreateStatusText("HOOK: WaitingForProcess");
        _mapStatus = CreateStatusText("MAP: --");
        _countStatus = CreateStatusText("DROPS: 0");
        _searchBox = CreateSearchBox();
        _itemsControl = CreateItemsControl();

        Content = BuildLayout();

        _overlayToggleButton.Click += OnOverlayToggleClicked;
        _lockToggleButton.Click += OnLockToggleClicked;
        _cornerButton.Click += OnCornerClicked;
        _legendaryOnlyButton.Click += OnLegendaryOnlyClicked;
        _refreshButton.Click += OnRefreshClicked;
        _searchBox.TextChanged += OnSearchTextChanged;
        _overlayWindow.ClickThroughChanged += OnOverlayClickThroughChanged;
        _locationProvider.LocationChanged += OnLocationChanged;
        _locationProvider.StatusChanged += OnStatusChanged;

        UpdateLegendaryButtonStyle();
        UpdateToggleButtonStyle();
        _lockToggleButton.Background = _overlayWindow.IsClickThrough ? YellowActive : YellowInactive;

        _ = RefreshSafeAsync();
    }

    protected override void OnClosed(EventArgs e)
    {
        _overlayToggleButton.Click -= OnOverlayToggleClicked;
        _lockToggleButton.Click -= OnLockToggleClicked;
        _cornerButton.Click -= OnCornerClicked;
        _legendaryOnlyButton.Click -= OnLegendaryOnlyClicked;
        _refreshButton.Click -= OnRefreshClicked;
        _searchBox.TextChanged -= OnSearchTextChanged;
        _overlayWindow.ClickThroughChanged -= OnOverlayClickThroughChanged;
        _locationProvider.LocationChanged -= OnLocationChanged;
        _locationProvider.StatusChanged -= OnStatusChanged;
        base.OnClosed(e);
    }

    private Control BuildLayout()
    {
        Control sidebar = BuildSidebar();
        Control content = BuildContent();

        var dock = new DockPanel();
        DockPanel.SetDock(sidebar, Dock.Left);
        dock.Children.Add(sidebar);
        dock.Children.Add(content);
        return dock;
    }

    private Control BuildSidebar()
    {
        var header = new StackPanel { Spacing = 2 };
        header.Children.Add(new TextBlock
        {
            Text = "ECHO-NET",
            Foreground = DeepText,
            FontWeight = FontWeight.Bold,
            FontSize = 16,
        });
        header.Children.Add(new TextBlock
        {
            Text = "PROTON LOOT POOLS",
            Foreground = DeepText,
            FontSize = 11,
        });

        var buttonStack = new StackPanel { Spacing = 8 };
        buttonStack.Children.Add(_overlayToggleButton);
        buttonStack.Children.Add(_lockToggleButton);
        buttonStack.Children.Add(_cornerButton);
        buttonStack.Children.Add(_legendaryOnlyButton);
        buttonStack.Children.Add(_refreshButton);

        var statusStack = new StackPanel { Spacing = 3 };
        statusStack.Children.Add(_hookStatus);
        statusStack.Children.Add(_mapStatus);
        statusStack.Children.Add(_countStatus);
        statusStack.Children.Add(new TextBlock
        {
            Text = $"OVERLAY: {_overlayWindow.BackendDescription}",
            Foreground = YellowActive,
            FontSize = 9,
            TextWrapping = TextWrapping.Wrap,
        });
        statusStack.Children.Add(new TextBlock
        {
            Text = $"GPU ({_gpuPreference}): {_gpuProfile.Summary}",
            Foreground = new SolidColorBrush(Color.Parse("#B8D8E8")),
            FontSize = 9,
            TextWrapping = TextWrapping.Wrap,
        });

        var statusCard = new Border
        {
            Background = new SolidColorBrush(Color.Parse("#122633")),
            CornerRadius = new CornerRadius(4),
            Padding = new Thickness(6),
            Child = statusStack,
        };

        var innerDock = new DockPanel();
        DockPanel.SetDock(statusCard, Dock.Bottom);
        innerDock.Children.Add(statusCard);
        innerDock.Children.Add(new ScrollViewer { Content = buttonStack, Margin = new Thickness(0, 12, 0, 8) });

        var outerDock = new DockPanel();
        DockPanel.SetDock(header, Dock.Top);
        outerDock.Children.Add(header);
        outerDock.Children.Add(innerDock);

        return new Border
        {
            Width = 248,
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
            BorderThickness = new Thickness(0, 0, 2, 0),
            Padding = new Thickness(10),
            Child = outerDock,
        };
    }

    private Control BuildContent()
    {
        var searchBar = new DockPanel { Margin = new Thickness(8) };
        Button clearButton = CreateYellowButton("CLEAR");
        clearButton.Click += OnClearClicked;
        clearButton.Width = 80;
        DockPanel.SetDock(clearButton, Dock.Right);
        searchBar.Children.Add(clearButton);
        searchBar.Children.Add(_searchBox);

        var scroll = new ScrollViewer
        {
            Content = _itemsControl,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            Margin = new Thickness(8),
        };

        var dock = new DockPanel();
        DockPanel.SetDock(searchBar, Dock.Top);
        dock.Children.Add(searchBar);
        dock.Children.Add(scroll);
        return new Border
        {
            Background = PanelBackground,
            Child = dock,
        };
    }

    private static Button CreateYellowButton(string text) => new()
    {
        Content = text,
        Background = YellowActive,
        Foreground = DeepText,
        FontWeight = FontWeight.Bold,
        HorizontalAlignment = HorizontalAlignment.Stretch,
        HorizontalContentAlignment = HorizontalAlignment.Center,
        Padding = new Thickness(6, 4),
    };

    private static TextBlock CreateStatusText(string initial) => new()
    {
        Text = initial,
        Foreground = new SolidColorBrush(Color.Parse("#63C5E8")),
        FontSize = 10,
    };

    private static TextBox CreateSearchBox() => new()
    {
        Watermark = "Search item, enemy, or location...",
        Margin = new Thickness(0, 0, 8, 0),
        HorizontalAlignment = HorizontalAlignment.Stretch,
    };

    private ItemsControl CreateItemsControl() => new()
    {
        ItemsSource = _rows,
        ItemTemplate = new FuncDataTemplate<MainDropRow>((row, _) => BuildRowView(row)),
    };

    private Control BuildRowView(MainDropRow? row)
    {
        if (row is null)
        {
            return new Panel();
        }

        var rarityBrush = new SolidColorBrush(OverlayWindow.RarityColor(row.Rarity));
        var checkBox = new CheckBox
        {
            IsChecked = row.IsHuntTarget,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 0, 8, 0),
        };
        checkBox.IsCheckedChanged += async (_, _) =>
            await OnHuntCheckChangedAsync(row, checkBox.IsChecked == true).ConfigureAwait(true);

        var stack = new StackPanel { Spacing = 1 };
        stack.Children.Add(new TextBlock
        {
            Text = row.ItemName,
            Foreground = rarityBrush,
            FontWeight = FontWeight.Bold,
            FontSize = 12,
        });
        stack.Children.Add(new TextBlock
        {
            Text = row.EnemyName,
            Foreground = BevelBorder,
            FontSize = 11,
        });
        stack.Children.Add(new TextBlock
        {
            Text = row.ChanceDisplay,
            Foreground = new SolidColorBrush(Color.Parse("#B8D8E8")),
            FontSize = 10,
        });
        stack.Children.Add(new TextBlock
        {
            Text = $"@ {row.LocationName}",
            Foreground = new SolidColorBrush(Color.Parse("#7FA9BD")),
            FontSize = 10,
        });

        var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*") };
        Grid.SetColumn(checkBox, 0);
        Grid.SetColumn(stack, 1);
        grid.Children.Add(checkBox);
        grid.Children.Add(stack);

        return new Border
        {
            Background = new SolidColorBrush(Color.Parse("#1E3D50")),
            BorderBrush = PanelBorder,
            BorderThickness = new Thickness(0, 0, 0, 1),
            Padding = new Thickness(6, 4),
            Child = grid,
        };
    }

    private async Task OnHuntCheckChangedAsync(MainDropRow row, bool isChecked)
    {
        try
        {
            using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(10));
            await _repository.SetHuntTargetAsync(row.ItemId, row.EnemyId, isChecked, cts.Token).ConfigureAwait(true);
            row.IsHuntTarget = isChecked;
            await _overlayWindow.RefreshAsync(cts.Token).ConfigureAwait(true);
        }
        catch (OperationCanceledException)
        {
#pragma warning disable CA1848
            _logger.LogDebug("Hunt target update canceled.");
#pragma warning restore CA1848
        }
        catch (Exception ex)
        {
#pragma warning disable CA1848
            _logger.LogError(ex, "Failed to update hunt target.");
#pragma warning restore CA1848
        }
    }

    private void OnOverlayToggleClicked(object? sender, RoutedEventArgs e)
    {
        _overlayOn = !_overlayOn;
        UpdateToggleButtonStyle();
        _overlayWindow.SetOverlayVisible(_overlayOn);
    }

    private void OnLockToggleClicked(object? sender, RoutedEventArgs e)
    {
        _overlayWindow.SetClickThrough(!_overlayWindow.IsClickThrough);
        _lockToggleButton.Background = _overlayWindow.IsClickThrough ? YellowActive : YellowInactive;
        _lockToggleButton.Content = _overlayWindow.IsClickThrough ? "UNLOCK OVERLAY" : "LOCK OVERLAY";
    }

    private void OnCornerClicked(object? sender, RoutedEventArgs e)
    {
        OverlayCorner next = _overlayWindow.CycleCorner();
        _cornerButton.Content = $"CORNER: {next}";
    }

    private void OnLegendaryOnlyClicked(object? sender, RoutedEventArgs e)
    {
        _legendaryOnly = !_legendaryOnly;
        UpdateLegendaryButtonStyle();
        ApplyFilter();
    }

    private void OnRefreshClicked(object? sender, RoutedEventArgs e)
    {
        _ = RefreshSafeAsync();
    }

    private void OnClearClicked(object? sender, RoutedEventArgs e)
    {
        _searchBox.Text = string.Empty;
    }

    private void OnSearchTextChanged(object? sender, TextChangedEventArgs e)
    {
        ApplyFilter();
    }

    private void OnOverlayClickThroughChanged(object? sender, bool enabled)
    {
        Dispatcher.UIThread.Post(() =>
        {
            _lockToggleButton.Background = enabled ? YellowActive : YellowInactive;
            _lockToggleButton.Content = enabled ? "UNLOCK OVERLAY" : "LOCK OVERLAY";
        });
    }

    private void OnLocationChanged(object? sender, GameLocation location)
    {
        Dispatcher.UIThread.Post(() => _mapStatus.Text = $"MAP: {location.MapCode}");
    }

    private void OnStatusChanged(object? sender, GameHookStatus status)
    {
        Dispatcher.UIThread.Post(() => _hookStatus.Text = $"HOOK: {status}");
    }

    private void UpdateToggleButtonStyle()
    {
        _overlayToggleButton.Content = _overlayOn ? "OVERLAY: ON" : "OVERLAY: OFF";
        _overlayToggleButton.Background = _overlayOn ? YellowActive : YellowInactive;
    }

    private void UpdateLegendaryButtonStyle()
    {
        _legendaryOnlyButton.Background = _legendaryOnly ? YellowActive : YellowInactive;
    }

    private void ApplyFilter()
    {
        string query = _searchBox.Text?.Trim() ?? string.Empty;
        _rows.Clear();

        foreach (MainDropRow row in _allRows)
        {
            if (_legendaryOnly && row.Rarity < Rarity.Legendary)
            {
                continue;
            }

            if (query.Length > 0
                && !row.ItemName.Contains(query, StringComparison.OrdinalIgnoreCase)
                && !row.EnemyName.Contains(query, StringComparison.OrdinalIgnoreCase)
                && !row.LocationName.Contains(query, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            _rows.Add(row);
        }

        _countStatus.Text = $"DROPS: {_rows.Count}";
    }

    private async Task RefreshSafeAsync()
    {
        try
        {
            using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(15));
            await RefreshAsync(cts.Token).ConfigureAwait(true);
        }
        catch (OperationCanceledException)
        {
#pragma warning disable CA1848
            _logger.LogDebug("Main refresh canceled.");
#pragma warning restore CA1848
        }
        catch (Exception ex)
        {
#pragma warning disable CA1848
            _logger.LogError(ex, "Main refresh failed.");
#pragma warning restore CA1848
        }
    }

    private async Task RefreshAsync(CancellationToken ct)
    {
        IReadOnlyList<DropEntry> drops = await _repository
            .SearchAsync(null, Rarity.Common, ct)
            .ConfigureAwait(true);

        IReadOnlyList<DropEntry> huntDrops = await _repository
            .GetActiveHuntDropsAsync(ct)
            .ConfigureAwait(true);

        var huntSet = new HashSet<(int, int)>();
        foreach (DropEntry entry in huntDrops)
        {
            huntSet.Add((entry.ItemId, entry.EnemyId));
        }

        _allRows.Clear();
        foreach (DropEntry entry in drops)
        {
            _allRows.Add(new MainDropRow(
                entry.ItemId,
                entry.EnemyId,
                entry.ItemName,
                entry.Rarity,
                entry.EnemyName,
                OverlayWindow.FormatChance(entry),
                entry.LocationName,
                huntSet.Contains((entry.ItemId, entry.EnemyId))));
        }

        ApplyFilter();
        await _overlayWindow.RefreshAsync(ct).ConfigureAwait(true);
    }
}

internal sealed class MainDropRow
{
    public MainDropRow(
        int itemId,
        int enemyId,
        string itemName,
        Rarity rarity,
        string enemyName,
        string chanceDisplay,
        string locationName,
        bool isHuntTarget)
    {
        ItemId = itemId;
        EnemyId = enemyId;
        ItemName = itemName ?? throw new ArgumentNullException(nameof(itemName));
        Rarity = rarity;
        EnemyName = enemyName ?? throw new ArgumentNullException(nameof(enemyName));
        ChanceDisplay = chanceDisplay ?? throw new ArgumentNullException(nameof(chanceDisplay));
        LocationName = locationName ?? throw new ArgumentNullException(nameof(locationName));
        IsHuntTarget = isHuntTarget;
    }

    public int ItemId { get; }

    public int EnemyId { get; }

    public string ItemName { get; }

    public Rarity Rarity { get; }

    public string EnemyName { get; }

    public string ChanceDisplay { get; }

    public string LocationName { get; }

    public bool IsHuntTarget { get; set; }
}
