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
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.Threading;
using BorderlandsItemPoolHelper.App.Linux.Gpu;
using BorderlandsItemPoolHelper.App.Linux.Wayland;
using BorderlandsItemPoolHelper.Core;
using Microsoft.Extensions.Logging;

namespace BorderlandsItemPoolHelper.App.Linux.Views;

public sealed class MainWindow : Window
{
    private const string GridColumnSpec = "44,185,84,84,150,150,66,42,42,84";

    private static readonly IBrush YellowActive = new SolidColorBrush(Color.Parse("#FFCC00"));
    private static readonly IBrush YellowInactive = new SolidColorBrush(Color.Parse("#D4BC19"));
    private static readonly IBrush DeepText = new SolidColorBrush(Color.Parse("#101820"));
    private static readonly IBrush PanelBackground = new SolidColorBrush(Color.Parse("#183242"));
    private static readonly IBrush RowAltBackground = new SolidColorBrush(Color.Parse("#1E3D50"));
    private static readonly IBrush HeaderBackground = new SolidColorBrush(Color.Parse("#122633"));
    private static readonly IBrush PanelBorder = new SolidColorBrush(Color.Parse("#0B161E"));
    private static readonly IBrush BevelBorder = new SolidColorBrush(Color.Parse("#63C5E8"));
    private static readonly IBrush MutedText = new SolidColorBrush(Color.Parse("#B8D8E8"));
    private static readonly IBrush ScrollThumbBrush = new SolidColorBrush(Color.Parse("#3887A4"));
    private static readonly IBrush ScrollTrackBrush = new SolidColorBrush(Color.Parse("#284C68"));

    private readonly IDropRepository _repository;
    private readonly ILocationProvider _locationProvider;
    private readonly OverlayWindow _overlayWindow;
    private readonly LinuxOverlaySettingsStore _overlaySettingsStore;
    private readonly ChatTabView _chatTabView;
    private readonly SettingsTabView _settingsTabView;
    private readonly GpuProfile _gpuProfile;
    private readonly GpuPreference _gpuPreference;
    private readonly ILogger<MainWindow> _logger;

    private readonly ObservableCollection<MainDropRow> _rows = new();
    private readonly List<MainDropRow> _allRows = new();

    private readonly Button _overlayToggleButton;
    private readonly Button _lockToggleButton;
    private readonly Button _cornerButton;
    private readonly Button _currentMapOnlyButton;
    private readonly Button _refreshButton;
    private readonly TextBlock _hookStatus;
    private readonly TextBlock _mapStatus;
    private readonly TextBlock _countStatus;
    private readonly TextBox _itemSearchBox;
    private readonly TextBox _locationSearchBox;
    private readonly ComboBox _rarityCombo;
    private readonly ComboBox _dlcCombo;
    private readonly ItemsControl _itemsControl;

    private string? _currentMapCode;
    private bool _overlayOn = true;
    private bool _currentMapOnly;
    private bool _suppressFilterReload;

    private sealed record RarityFilterOption(Rarity? Value, string Label)
    {
        public override string ToString() => Label;
    }

    private sealed record DlcFilterOption(string? Code, string Label)
    {
        public override string ToString() => Label;
    }

    public MainWindow(
        IDropRepository repository,
        ILocationProvider locationProvider,
        OverlayWindow overlayWindow,
        LinuxOverlaySettingsStore overlaySettingsStore,
        ChatTabView chatTabView,
        SettingsTabView settingsTabView,
        GpuProfile gpuProfile,
        GpuPreference gpuPreference,
        ILogger<MainWindow> logger)
    {
        _repository = repository ?? throw new ArgumentNullException(nameof(repository));
        _locationProvider = locationProvider ?? throw new ArgumentNullException(nameof(locationProvider));
        _overlayWindow = overlayWindow ?? throw new ArgumentNullException(nameof(overlayWindow));
        _overlaySettingsStore = overlaySettingsStore ?? throw new ArgumentNullException(nameof(overlaySettingsStore));
        _chatTabView = chatTabView ?? throw new ArgumentNullException(nameof(chatTabView));
        _settingsTabView = settingsTabView ?? throw new ArgumentNullException(nameof(settingsTabView));
        _gpuProfile = gpuProfile ?? throw new ArgumentNullException(nameof(gpuProfile));
        _gpuPreference = gpuPreference;
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));

        _currentMapCode = _locationProvider.CurrentMapCode;

        Title = "ECHO-net Loot Pools (Linux Proton)";
        Width = 1280;
        Height = 780;

        ApplyEchoScrollbarStyles();

        _overlayToggleButton = CreateYellowButton("OVERLAY: ON");
        _lockToggleButton = CreateYellowButton("UNLOCK OVERLAY");
        _cornerButton = CreateYellowButton($"CORNER: {_overlayWindow.CurrentCorner}");
        _currentMapOnlyButton = CreateYellowButton("CURRENT MAP ONLY");
        _refreshButton = CreateYellowButton("REFRESH POOLS");
        _hookStatus = CreateStatusText($"HOOK: {_locationProvider.Status}");
        _mapStatus = CreateStatusText($"MAP: {_currentMapCode ?? "--"}");
        _countStatus = CreateStatusText("DROPS: 0");
        _itemSearchBox = CreateFilterBox("Item name...");
        _locationSearchBox = CreateFilterBox("Location name...");
        _rarityCombo = CreateRarityCombo();
        _dlcCombo = CreateDlcCombo();
        _itemsControl = CreateItemsControl();

        Content = BuildLayout();

        _overlayToggleButton.Click += OnOverlayToggleClicked;
        _lockToggleButton.Click += OnLockToggleClicked;
        _cornerButton.Click += OnCornerClicked;
        _currentMapOnlyButton.Click += OnCurrentMapOnlyClicked;
        _refreshButton.Click += OnRefreshClicked;
        _itemSearchBox.TextChanged += OnFilterChanged;
        _locationSearchBox.TextChanged += OnFilterChanged;
        _rarityCombo.SelectionChanged += OnFilterSelectionChanged;
        _dlcCombo.SelectionChanged += OnFilterSelectionChanged;
        _overlayWindow.ClickThroughChanged += OnOverlayClickThroughChanged;
        _overlaySettingsStore.SettingsChanged += OnOverlaySettingsChanged;
        _locationProvider.LocationChanged += OnLocationChanged;
        _locationProvider.StatusChanged += OnStatusChanged;
        KeyDown += OnMainWindowKeyDown;

        UpdateToggleButtonStyle();
        UpdateLockButtonStyle();
        UpdateCurrentMapButtonStyle();

        _ = LoadCampaignsSafeAsync();
        _ = RefreshSafeAsync();
    }

    protected override void OnClosed(EventArgs e)
    {
        _overlayToggleButton.Click -= OnOverlayToggleClicked;
        _lockToggleButton.Click -= OnLockToggleClicked;
        _cornerButton.Click -= OnCornerClicked;
        _currentMapOnlyButton.Click -= OnCurrentMapOnlyClicked;
        _refreshButton.Click -= OnRefreshClicked;
        _itemSearchBox.TextChanged -= OnFilterChanged;
        _locationSearchBox.TextChanged -= OnFilterChanged;
        _rarityCombo.SelectionChanged -= OnFilterSelectionChanged;
        _dlcCombo.SelectionChanged -= OnFilterSelectionChanged;
        _overlayWindow.ClickThroughChanged -= OnOverlayClickThroughChanged;
        _overlaySettingsStore.SettingsChanged -= OnOverlaySettingsChanged;
        _locationProvider.LocationChanged -= OnLocationChanged;
        _locationProvider.StatusChanged -= OnStatusChanged;
        KeyDown -= OnMainWindowKeyDown;
        base.OnClosed(e);
    }

    private void ApplyEchoScrollbarStyles()
    {
        Styles.Add(new Style(x => x.OfType<ScrollBar>())
        {
            Setters =
            {
                new Setter(BackgroundProperty, ScrollTrackBrush),
            },
        });
        Styles.Add(new Style(x => x.OfType<ScrollBar>().Descendant().OfType<Thumb>())
        {
            Setters =
            {
                new Setter(BackgroundProperty, ScrollThumbBrush),
            },
        });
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
            FontSize = 18,
        });
        header.Children.Add(new TextBlock
        {
            Text = "PROTON LOOT POOLS",
            Foreground = DeepText,
            FontWeight = FontWeight.SemiBold,
            FontSize = 11,
        });

        var buttonStack = new StackPanel { Spacing = 8 };
        buttonStack.Children.Add(_overlayToggleButton);
        buttonStack.Children.Add(_lockToggleButton);
        buttonStack.Children.Add(_cornerButton);
        buttonStack.Children.Add(_currentMapOnlyButton);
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
            Foreground = MutedText,
            FontSize = 9,
            TextWrapping = TextWrapping.Wrap,
        });

        var statusCard = new Border
        {
            Background = HeaderBackground,
            BorderBrush = BevelBorder,
            BorderThickness = new Thickness(1),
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
        var filterGrid = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("*,*,150,210,80"),
            ColumnSpacing = 8,
            Margin = new Thickness(8, 8, 8, 6),
        };
        Button clearButton = CreateYellowButton("CLEAR");
        clearButton.Click += OnClearClicked;

        filterGrid.Children.Add(_itemSearchBox);
        Grid.SetColumn(_locationSearchBox, 1);
        filterGrid.Children.Add(_locationSearchBox);
        Grid.SetColumn(_rarityCombo, 2);
        filterGrid.Children.Add(_rarityCombo);
        Grid.SetColumn(_dlcCombo, 3);
        filterGrid.Children.Add(_dlcCombo);
        Grid.SetColumn(clearButton, 4);
        filterGrid.Children.Add(clearButton);

        Control tableHeader = BuildTableHeader();

        var tableStack = new DockPanel();
        DockPanel.SetDock(tableHeader, Dock.Top);
        tableStack.Children.Add(tableHeader);
        tableStack.Children.Add(new ScrollViewer
        {
            Content = _itemsControl,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
        });

        var tableScroll = new ScrollViewer
        {
            Content = tableStack,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
            VerticalScrollBarVisibility = ScrollBarVisibility.Disabled,
            Margin = new Thickness(8, 0, 8, 8),
        };

        var tableFrame = new Border
        {
            BorderBrush = BevelBorder,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(3),
            Background = PanelBackground,
            Child = tableScroll,
        };

        var lootDock = new DockPanel { Background = PanelBackground };
        DockPanel.SetDock(filterGrid, Dock.Top);
        lootDock.Children.Add(filterGrid);
        lootDock.Children.Add(tableFrame);

        var tabContentHost = new ContentControl { Background = PanelBackground };
        Button[] tabButtons = new Button[3];

        void SelectTab(int index)
        {
            for (int i = 0; i < tabButtons.Length; i++)
            {
                bool isActive = i == index;
                Button btn = tabButtons[i];
                btn.Background = isActive ? YellowActive : RowAltBackground;
                btn.Foreground = isActive ? DeepText : MutedText;
                btn.BorderBrush = isActive ? PanelBorder : BevelBorder;
                btn.FontWeight = isActive ? FontWeight.Bold : FontWeight.SemiBold;
            }

            switch (index)
            {
                case 0:
                    tabContentHost.Content = lootDock;
                    break;
                case 1:
                    _chatTabView.RefreshHeader();
                    tabContentHost.Content = _chatTabView;
                    break;
                case 2:
                    _settingsTabView.ReloadFromStore();
                    tabContentHost.Content = _settingsTabView;
                    break;
            }
        }

        Button CreateTabButton(string label, int index)
        {
            var button = new Button
            {
                Content = label,
                FontSize = 12,
                Padding = new Thickness(18, 7),
                CornerRadius = new CornerRadius(4, 4, 0, 0),
                BorderThickness = new Thickness(1, 1, 1, 0),
            };
            button.Click += (_, _) => SelectTab(index);
            return button;
        }

        tabButtons[0] = CreateTabButton("LOOT POOLS", 0);
        tabButtons[1] = CreateTabButton("ECHO-AI CHAT", 1);
        tabButtons[2] = CreateTabButton("SETTINGS", 2);

        var tabStack = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 6,
        };
        foreach (Button btn in tabButtons)
        {
            tabStack.Children.Add(btn);
        }

        var tabStrip = new Border
        {
            Background = HeaderBackground,
            BorderBrush = BevelBorder,
            BorderThickness = new Thickness(0, 0, 0, 2),
            Padding = new Thickness(8, 8, 8, 0),
            Child = tabStack,
        };

        var outerDock = new DockPanel { Background = PanelBackground };
        DockPanel.SetDock(tabStrip, Dock.Top);
        outerDock.Children.Add(tabStrip);
        outerDock.Children.Add(tabContentHost);

        SelectTab(0);

        return new Border
        {
            Background = PanelBackground,
            Child = outerDock,
        };
    }

    private static Control BuildTableHeader()
    {
        var grid = new Grid { ColumnDefinitions = new ColumnDefinitions(GridColumnSpec) };
        string[] columns = ["HUNT", "ITEM", "RARITY", "TYPE", "ENEMY", "LOCATION", "CHANCE", "50%", "90%", "STATUS"];
        for (int i = 0; i < columns.Length; i++)
        {
            var tb = new TextBlock
            {
                Text = columns[i],
                Foreground = BevelBorder,
                FontWeight = FontWeight.Bold,
                FontSize = 11,
                HorizontalAlignment = i is 0 or 6 or 7 or 8 ? HorizontalAlignment.Center : HorizontalAlignment.Left,
                VerticalAlignment = VerticalAlignment.Center,
            };
            Grid.SetColumn(tb, i);
            grid.Children.Add(tb);
        }

        return new Border
        {
            Background = HeaderBackground,
            BorderBrush = BevelBorder,
            BorderThickness = new Thickness(0, 0, 0, 1),
            Padding = new Thickness(6, 6),
            Child = grid,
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
        Padding = new Thickness(6, 5),
    };

    private static TextBlock CreateStatusText(string initial) => new()
    {
        Text = initial,
        Foreground = BevelBorder,
        FontSize = 10,
    };

    private static TextBox CreateFilterBox(string watermark) => new()
    {
        Watermark = watermark,
        HorizontalAlignment = HorizontalAlignment.Stretch,
    };

    private static ComboBox CreateRarityCombo()
    {
        var combo = new ComboBox
        {
            HorizontalAlignment = HorizontalAlignment.Stretch,
            ItemsSource = new RarityFilterOption[]
            {
                new(null, "All Rarities"),
                new(Rarity.Rare, "Rare"),
                new(Rarity.Epic, "Epic"),
                new(Rarity.ETech, "E-Tech"),
                new(Rarity.Unique, "Unique"),
                new(Rarity.Legendary, "Legendary"),
                new(Rarity.Seraph, "Seraph"),
                new(Rarity.Pearlescent, "Pearlescent"),
                new(Rarity.Effervescent, "Effervescent"),
            },
            SelectedIndex = 0,
        };
        return combo;
    }

    private static ComboBox CreateDlcCombo() => new()
    {
        HorizontalAlignment = HorizontalAlignment.Stretch,
        ItemsSource = new DlcFilterOption[] { new(null, "All DLCs") },
        SelectedIndex = 0,
    };

    private ItemsControl CreateItemsControl() => new()
    {
        ItemsSource = _rows,
        ItemsPanel = new FuncTemplate<Panel?>(() => new VirtualizingStackPanel()),
        ItemTemplate = new FuncDataTemplate<MainDropRow>((row, _) => BuildRowView(row)),
    };

    private Control BuildRowView(MainDropRow? row)
    {
        if (row is null)
        {
            return new Panel();
        }

        bool isCurrentMap = !string.IsNullOrEmpty(_currentMapCode)
            && string.Equals(row.MapCode, _currentMapCode, StringComparison.OrdinalIgnoreCase);

        var grid = new Grid { ColumnDefinitions = new ColumnDefinitions(GridColumnSpec) };

        var checkBox = new CheckBox
        {
            IsChecked = row.IsHuntTarget,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
        };
        checkBox.IsCheckedChanged += async (_, _) =>
            await OnHuntCheckChangedAsync(row, checkBox.IsChecked == true).ConfigureAwait(true);
        Grid.SetColumn(checkBox, 0);
        grid.Children.Add(checkBox);

        FontWeight itemWeight = isCurrentMap ? FontWeight.Bold : FontWeight.SemiBold;
        FontWeight textWeight = isCurrentMap ? FontWeight.Bold : FontWeight.Normal;
        var rarityBrush = new SolidColorBrush(OverlayWindow.RarityColor(row.Rarity));

        AddGridCell(grid, 1, row.ItemName, rarityBrush, itemWeight, HorizontalAlignment.Left);
        AddGridCell(grid, 2, row.Rarity.ToString(), rarityBrush, textWeight, HorizontalAlignment.Left);
        AddGridCell(grid, 3, row.ItemType.ToString(), MutedText, textWeight, HorizontalAlignment.Left);
        AddGridCell(grid, 4, row.EnemyName, BevelBorder, textWeight, HorizontalAlignment.Left);
        AddGridCell(grid, 5, row.LocationName, isCurrentMap ? YellowActive : MutedText, textWeight, HorizontalAlignment.Left);
        AddGridCell(grid, 6, row.ChanceDisplay, MutedText, textWeight, HorizontalAlignment.Center);
        AddGridCell(grid, 7, row.Kills50.ToString(CultureInfo.InvariantCulture), MutedText, textWeight, HorizontalAlignment.Center);
        AddGridCell(grid, 8, row.Kills90.ToString(CultureInfo.InvariantCulture), MutedText, textWeight, HorizontalAlignment.Center);
        AddGridCell(grid, 9, row.StatusDisplay, MutedText, textWeight, HorizontalAlignment.Left);

        return new Border
        {
            Background = isCurrentMap ? RowAltBackground : (row.RowIndex % 2 == 0 ? PanelBackground : RowAltBackground),
            BorderBrush = isCurrentMap ? BevelBorder : PanelBorder,
            BorderThickness = isCurrentMap ? new Thickness(2, 0, 0, 1) : new Thickness(0, 0, 0, 1),
            Padding = new Thickness(6, 4),
            Child = grid,
        };
    }

    private static void AddGridCell(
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
            FontSize = 11,
            HorizontalAlignment = alignment,
            VerticalAlignment = VerticalAlignment.Center,
            TextTrimming = TextTrimming.CharacterEllipsis,
            Margin = new Thickness(0, 0, 6, 0),
        };
        Grid.SetColumn(tb, column);
        grid.Children.Add(tb);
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
        UpdateLockButtonStyle();
    }

    private void OnCornerClicked(object? sender, RoutedEventArgs e)
    {
        OverlayCorner next = _overlayWindow.CycleCorner();
        _cornerButton.Content = $"CORNER: {next}";
    }

    private void OnCurrentMapOnlyClicked(object? sender, RoutedEventArgs e)
    {
        _currentMapOnly = !_currentMapOnly;
        UpdateCurrentMapButtonStyle();
        ApplyFilter();
    }

    private void OnRefreshClicked(object? sender, RoutedEventArgs e)
    {
        _ = RefreshSafeAsync();
    }

    private void OnClearClicked(object? sender, RoutedEventArgs e)
    {
        _suppressFilterReload = true;
        try
        {
            _itemSearchBox.Text = string.Empty;
            _locationSearchBox.Text = string.Empty;
            _rarityCombo.SelectedIndex = 0;
            _dlcCombo.SelectedIndex = 0;
        }
        finally
        {
            _suppressFilterReload = false;
        }

        _ = RefreshSafeAsync();
    }

    private void OnFilterChanged(object? sender, TextChangedEventArgs e)
    {
        if (!_suppressFilterReload)
        {
            _ = RefreshSafeAsync();
        }
    }

    private void OnFilterSelectionChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (!_suppressFilterReload)
        {
            _ = RefreshSafeAsync();
        }
    }

    private void OnOverlaySettingsChanged(object? sender, LinuxOverlaySettings settings)
    {
        Dispatcher.UIThread.Post(() =>
        {
            UpdateToggleButtonStyle();
            UpdateLockButtonStyle();
        });
    }

    private void OnMainWindowKeyDown(object? sender, KeyEventArgs e)
    {
        if (FocusManager?.GetFocusedElement() is TextBox)
        {
            return;
        }

        LinuxOverlaySettings settings = _overlaySettingsStore.Current;
        if (settings.ToggleOverlayHotkey.Matches(e.KeyModifiers, e.Key))
        {
            e.Handled = true;
            _overlayOn = !_overlayOn;
            UpdateToggleButtonStyle();
            _overlayWindow.SetOverlayVisible(_overlayOn);
        }
        else if (settings.ToggleLockHotkey.Matches(e.KeyModifiers, e.Key))
        {
            e.Handled = true;
            _overlayWindow.SetClickThrough(!_overlayWindow.IsClickThrough);
            UpdateLockButtonStyle();
        }
    }

    private void OnOverlayClickThroughChanged(object? sender, bool enabled)
    {
        Dispatcher.UIThread.Post(UpdateLockButtonStyle);
    }

    private void OnLocationChanged(object? sender, GameLocation location)
    {
        Dispatcher.UIThread.Post(() =>
        {
            _currentMapCode = location.MapCode;
            _mapStatus.Text = $"MAP: {location.MapCode}";
            ApplyFilter();
        });
    }

    private void OnStatusChanged(object? sender, GameHookStatus status)
    {
        Dispatcher.UIThread.Post(() =>
        {
            _hookStatus.Text = $"HOOK: {status}";
            if (status is GameHookStatus.ProcessExited or GameHookStatus.WaitingForProcess)
            {
                _currentMapCode = null;
                _mapStatus.Text = "MAP: --";
                ApplyFilter();
            }
        });
    }

    private void UpdateToggleButtonStyle()
    {
        string key = _overlaySettingsStore.Current.ToggleOverlayHotkey.FormatDisplay().ToUpperInvariant();
        _overlayToggleButton.Content = _overlayOn ? $"OVERLAY: ON [{key}]" : $"OVERLAY: OFF [{key}]";
        _overlayToggleButton.Background = _overlayOn ? YellowActive : YellowInactive;
    }

    private void UpdateLockButtonStyle()
    {
        string key = _overlaySettingsStore.Current.ToggleLockHotkey.FormatDisplay().ToUpperInvariant();
        bool locked = _overlayWindow.IsClickThrough;
        _lockToggleButton.Content = locked ? $"UNLOCK OVERLAY [{key}]" : $"LOCK OVERLAY [{key}]";
        _lockToggleButton.Background = locked ? YellowActive : YellowInactive;
    }

    private void UpdateCurrentMapButtonStyle()
    {
        _currentMapOnlyButton.Background = _currentMapOnly ? YellowActive : YellowInactive;
    }

    private async Task LoadCampaignsSafeAsync()
    {
        try
        {
            using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(10));
            IReadOnlyList<CampaignInfo> campaigns = await _repository.GetCampaignsAsync(cts.Token).ConfigureAwait(true);

            var options = new List<DlcFilterOption>(campaigns.Count + 1)
            {
                new(null, "All DLCs"),
            };
            foreach (CampaignInfo campaign in campaigns)
            {
                options.Add(new DlcFilterOption(campaign.Code, campaign.DisplayName));
            }

            _suppressFilterReload = true;
            try
            {
                _dlcCombo.ItemsSource = options;
                _dlcCombo.SelectedIndex = 0;
            }
            finally
            {
                _suppressFilterReload = false;
            }
        }
        catch (Exception ex)
        {
#pragma warning disable CA1848
            _logger.LogError(ex, "Failed to load DLC campaigns.");
#pragma warning restore CA1848
        }
    }

    private void ApplyFilter()
    {
        _rows.Clear();

        int visibleIndex = 0;
        foreach (MainDropRow row in _allRows)
        {
            if (_currentMapOnly
                && !string.IsNullOrEmpty(_currentMapCode)
                && !string.Equals(row.MapCode, _currentMapCode, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            row.RowIndex = visibleIndex++;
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
        Rarity? exactRarity = (_rarityCombo.SelectedItem as RarityFilterOption)?.Value;
        string? campaignCode = (_dlcCombo.SelectedItem as DlcFilterOption)?.Code;
        var filter = new DropSearchFilter(
            ItemName: _itemSearchBox.Text?.Trim(),
            LocationName: _locationSearchBox.Text?.Trim(),
            ExactRarity: exactRarity,
            CampaignCode: campaignCode,
            MinRarity: Rarity.Common);

        IReadOnlyList<DropEntry> drops = await _repository
            .SearchFilteredAsync(filter, ct)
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
                entry.ItemType,
                entry.EnemyName,
                entry.MapCode,
                entry.LocationName,
                OverlayWindow.FormatChance(entry),
                DropMath.KillsForConfidence(entry.ItemDropChance, 0.5),
                DropMath.KillsForConfidence(entry.ItemDropChance, 0.9),
                entry.Verification switch
                {
                    Verification.Verified => "Verified",
                    Verification.CommunityEstimate => "Community",
                    _ => "Unverified",
                },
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
        ItemType itemType,
        string enemyName,
        string mapCode,
        string locationName,
        string chanceDisplay,
        int kills50,
        int kills90,
        string statusDisplay,
        bool isHuntTarget)
    {
        ItemId = itemId;
        EnemyId = enemyId;
        ItemName = itemName ?? throw new ArgumentNullException(nameof(itemName));
        Rarity = rarity;
        ItemType = itemType;
        EnemyName = enemyName ?? throw new ArgumentNullException(nameof(enemyName));
        MapCode = mapCode ?? throw new ArgumentNullException(nameof(mapCode));
        LocationName = locationName ?? throw new ArgumentNullException(nameof(locationName));
        ChanceDisplay = chanceDisplay ?? throw new ArgumentNullException(nameof(chanceDisplay));
        Kills50 = kills50;
        Kills90 = kills90;
        StatusDisplay = statusDisplay ?? throw new ArgumentNullException(nameof(statusDisplay));
        IsHuntTarget = isHuntTarget;
    }

    public int ItemId { get; }

    public int EnemyId { get; }

    public string ItemName { get; }

    public Rarity Rarity { get; }

    public ItemType ItemType { get; }

    public string EnemyName { get; }

    public string MapCode { get; }

    public string LocationName { get; }

    public string ChanceDisplay { get; }

    public int Kills50 { get; }

    public int Kills90 { get; }

    public string StatusDisplay { get; }

    public bool IsHuntTarget { get; set; }

    public int RowIndex { get; set; }
}
