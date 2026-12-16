using System;
using System.Globalization;
using System.IO;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using BorderlandsItemPoolHelper.App.Linux.Chat;
using BorderlandsItemPoolHelper.App.Linux.Wayland;

namespace BorderlandsItemPoolHelper.App.Linux.Views;

public sealed class SettingsTabView : UserControl
{
    private const string CapturePrompt = "PRESS KEYS (ESC TO CANCEL)...";
    private const string IdlePrompt = "Click SET then press any key combo (Esc to cancel).";

    private static readonly IBrush BorderHi = Brush.Parse("#3887A4");
    private static readonly IBrush BorderLo = Brush.Parse("#35657E");
    private static readonly IBrush BgDeep = Brush.Parse("#0B161E");
    private static readonly IBrush BgCard = Brush.Parse("#122633");
    private static readonly IBrush BgHeader = Brush.Parse("#183242");
    private static readonly IBrush Accent = Brush.Parse("#63C5E8");
    private static readonly IBrush Gold = Brush.Parse("#FFCC00");
    private static readonly IBrush GoldDim = Brush.Parse("#D4BC19");
    private static readonly IBrush Ink = Brush.Parse("#B8D8E8");
    private static readonly IBrush BrightInk = Brush.Parse("#E6F4FA");
    private static readonly IBrush Black = Brush.Parse("#101820");

    private readonly LinuxApiKeyStore _keyStore;
    private readonly LinuxChatService _chatService;
    private readonly LinuxOverlaySettingsStore _overlaySettingsStore;

    private readonly TextBox _txtToggleOverlayHotkey;
    private readonly TextBox _txtToggleLockHotkey;
    private readonly Slider _sliderOpacity;
    private readonly TextBlock _lblOpacityPct;
    private readonly TextBlock _lblHotkeyStatus;
    private readonly ComboBox _cmbProvider;
    private readonly NumericUpDown _numTimeoutSeconds;
    private readonly TextBox _txtGeminiKey;
    private readonly TextBlock _lblGeminiSource;
    private readonly TextBox _txtGroqKey;
    private readonly TextBlock _lblGroqSource;

    private bool _suppressOverlayChange;
    private bool _suppressProviderChange;
    private HotkeyCaptureTarget _captureTarget;

    private enum HotkeyCaptureTarget
    {
        None = 0,
        ToggleOverlay = 1,
        ToggleLock = 2,
    }

    public SettingsTabView(
        LinuxApiKeyStore keyStore,
        LinuxChatService chatService,
        LinuxOverlaySettingsStore overlaySettingsStore)
    {
        _keyStore = keyStore ?? throw new ArgumentNullException(nameof(keyStore));
        _chatService = chatService ?? throw new ArgumentNullException(nameof(chatService));
        _overlaySettingsStore = overlaySettingsStore ?? throw new ArgumentNullException(nameof(overlaySettingsStore));

        Background = BgDeep;

        _txtToggleOverlayHotkey = MakeReadOnlyBox();
        _txtToggleLockHotkey = MakeReadOnlyBox();
        _lblHotkeyStatus = MakeStatusLabel(IdlePrompt);

        _sliderOpacity = new Slider
        {
            Minimum = (int)Math.Round(LinuxOverlaySettings.MinOpacity * 100),
            Maximum = (int)Math.Round(LinuxOverlaySettings.MaxOpacity * 100),
            TickFrequency = 10,
            IsSnapToTickEnabled = false,
            VerticalAlignment = VerticalAlignment.Center,
        };

        _lblOpacityPct = new TextBlock
        {
            Text = "90%",
            Foreground = Gold,
            FontWeight = FontWeight.Bold,
            FontSize = 14,
            VerticalAlignment = VerticalAlignment.Center,
            HorizontalAlignment = HorizontalAlignment.Right,
            MinWidth = 52,
        };

        _cmbProvider = new ComboBox
        {
            HorizontalAlignment = HorizontalAlignment.Stretch,
            ItemsSource = new[]
            {
                "Google AI Studio — Gemini 3.6 Flash (gemini-3.6-flash)",
                "Groq — Qwen 3.8 27B (qwen/qwen3.8-27b)",
            },
        };

        _numTimeoutSeconds = new NumericUpDown
        {
            Minimum = LinuxApiKeyStore.MinTimeoutSeconds,
            Maximum = LinuxApiKeyStore.MaxTimeoutSeconds,
            Increment = 15,
            FormatString = "0",
            Width = 130,
            Background = BgHeader,
            Foreground = BrightInk,
            BorderBrush = BorderLo,
            BorderThickness = new Thickness(1),
            VerticalAlignment = VerticalAlignment.Center,
        };

        _txtGeminiKey = MakeKeyBox("Paste your Google AI Studio API key...");
        _lblGeminiSource = MakeStatusLabel("Not configured");
        _txtGroqKey = MakeKeyBox("Paste your Groq API key...");
        _lblGroqSource = MakeStatusLabel("Not configured");

        Content = BuildLayout();
        WireEvents();
        ReloadFromStore();
    }

    public event EventHandler? SettingsUpdated;

    public void ReloadFromStore()
    {
        LoadOverlaySettingsIntoUi();
        LoadProviderSelection();
        LoadKeyIntoUi(LlmProvider.Gemini, _txtGeminiKey, _lblGeminiSource);
        LoadKeyIntoUi(LlmProvider.Groq, _txtGroqKey, _lblGroqSource);
    }

    private Control BuildLayout()
    {
        var stack = new StackPanel
        {
            Spacing = 10,
            Margin = new Thickness(12),
        };

        stack.Children.Add(BuildHeaderCard());
        stack.Children.Add(BuildOverlayCard());
        stack.Children.Add(BuildProviderCard());
        stack.Children.Add(BuildKeyCard(
            "GOOGLE AI STUDIO API KEY (GEMINI 3.6 FLASH)",
            _txtGeminiKey,
            _lblGeminiSource,
            OnSaveGeminiClick,
            OnClearGeminiClick));
        stack.Children.Add(BuildKeyCard(
            "GROQ API KEY (QWEN 3.8 27B // qwen/qwen3.8-27b)",
            _txtGroqKey,
            _lblGroqSource,
            OnSaveGroqClick,
            OnClearGroqClick));
        stack.Children.Add(BuildSecurityCard());

        return new ScrollViewer
        {
            Content = stack,
            Background = BgDeep,
        };
    }

    private static Border BuildHeaderCard() => new()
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
        BorderBrush = Accent,
        BorderThickness = new Thickness(1),
        CornerRadius = new CornerRadius(4),
        Padding = new Thickness(14, 10),
        Child = new TextBlock
        {
            Text = "ECHO-NET // OVERLAY & AI SERVICE SETTINGS",
            Foreground = BrightInk,
            FontWeight = FontWeight.Bold,
            FontSize = 15,
        },
    };

    private Border BuildOverlayCard()
    {
        var stack = new StackPanel { Spacing = 8 };
        stack.Children.Add(MakeSectionHeading("OVERLAY HOTKEYS & OPACITY"));
        stack.Children.Add(BuildHotkeyRow(
            "TOGGLE OVERLAY:",
            _txtToggleOverlayHotkey,
            OnSetOverlayHotkeyClick,
            OnResetOverlayHotkeyClick));
        stack.Children.Add(BuildHotkeyRow(
            "LOCK / UNLOCK OVERLAY:",
            _txtToggleLockHotkey,
            OnSetLockHotkeyClick,
            OnResetLockHotkeyClick));

        var opacityGrid = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("180,*,60"),
            ColumnSpacing = 8,
        };
        var opacityLabel = new TextBlock
        {
            Text = "OVERLAY OPACITY:",
            Foreground = BrightInk,
            FontWeight = FontWeight.Bold,
            FontSize = 11,
            VerticalAlignment = VerticalAlignment.Center,
        };
        opacityGrid.Children.Add(opacityLabel);
        Grid.SetColumn(_sliderOpacity, 1);
        opacityGrid.Children.Add(_sliderOpacity);
        Grid.SetColumn(_lblOpacityPct, 2);
        opacityGrid.Children.Add(_lblOpacityPct);

        stack.Children.Add(opacityGrid);
        stack.Children.Add(_lblHotkeyStatus);

        return WrapCard(stack);
    }

    private static Grid BuildHotkeyRow(
        string caption,
        TextBox targetBox,
        EventHandler<RoutedEventArgs> onSet,
        EventHandler<RoutedEventArgs> onReset)
    {
        var grid = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("180,*,84,84"),
            ColumnSpacing = 8,
        };

        var label = new TextBlock
        {
            Text = caption,
            Foreground = BrightInk,
            FontWeight = FontWeight.Bold,
            FontSize = 11,
            VerticalAlignment = VerticalAlignment.Center,
        };

        Button btnSet = MakeYellowButton("SET", highlighted: true);
        btnSet.Click += onSet;

        Button btnReset = MakeYellowButton("RESET", highlighted: false);
        btnReset.Click += onReset;

        grid.Children.Add(label);
        Grid.SetColumn(targetBox, 1);
        grid.Children.Add(targetBox);
        Grid.SetColumn(btnSet, 2);
        grid.Children.Add(btnSet);
        Grid.SetColumn(btnReset, 3);
        grid.Children.Add(btnReset);
        return grid;
    }

    private Border BuildProviderCard()
    {
        var timeoutGrid = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("180,Auto,*"),
            ColumnSpacing = 10,
            Margin = new Thickness(0, 4, 0, 0),
        };
        var timeoutLabel = new TextBlock
        {
            Text = "REQUEST TIMEOUT (SEC):",
            Foreground = BrightInk,
            FontWeight = FontWeight.Bold,
            FontSize = 11,
            VerticalAlignment = VerticalAlignment.Center,
        };
        var timeoutHint = new TextBlock
        {
            Text = "Range: 10s – 600s (default: 300s)",
            Foreground = Ink,
            FontSize = 11,
            FontStyle = FontStyle.Italic,
            VerticalAlignment = VerticalAlignment.Center,
        };
        timeoutGrid.Children.Add(timeoutLabel);
        Grid.SetColumn(_numTimeoutSeconds, 1);
        timeoutGrid.Children.Add(_numTimeoutSeconds);
        Grid.SetColumn(timeoutHint, 2);
        timeoutGrid.Children.Add(timeoutHint);

        var stack = new StackPanel { Spacing = 6 };
        stack.Children.Add(MakeSectionHeading("ACTIVE AI SERVICE & TIMEOUT"));
        stack.Children.Add(_cmbProvider);
        stack.Children.Add(timeoutGrid);
        return WrapCard(stack);
    }

    private static Border BuildKeyCard(
        string heading,
        TextBox textBox,
        TextBlock statusLabel,
        EventHandler<RoutedEventArgs> onSave,
        EventHandler<RoutedEventArgs> onClear)
    {
        var row = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("*,102,84"),
            ColumnSpacing = 8,
        };
        Button btnSave = MakeYellowButton("SAVE KEY", highlighted: true);
        btnSave.Click += onSave;
        Button btnClear = MakeYellowButton("CLEAR", highlighted: false);
        btnClear.Click += onClear;

        row.Children.Add(textBox);
        Grid.SetColumn(btnSave, 1);
        row.Children.Add(btnSave);
        Grid.SetColumn(btnClear, 2);
        row.Children.Add(btnClear);

        var stack = new StackPanel { Spacing = 6 };
        stack.Children.Add(MakeSectionHeading(heading));
        stack.Children.Add(row);
        stack.Children.Add(statusLabel);
        return WrapCard(stack);
    }

    private static Border BuildSecurityCard()
    {
        var stack = new StackPanel { Spacing = 6 };
        stack.Children.Add(MakeSectionHeading("SECURITY & TOKEN GUARDRAILS"));
        stack.Children.Add(new TextBlock
        {
            Text =
                "• Saved keys are encrypted with AES-256-GCM (machine+user bound) and stored with chmod 0600 permissions.\n" +
                "• Keys placed in gemini.apikey.txt or groq.apikey.txt are automatically loaded in plain text above and sealed to encrypted storage.\n" +
                "• Both Gemini and Groq share the same Borderlands 2 system prompt, SQLite loot DB grounding, and token safeguards:\n" +
                "  600-char max prompt | 3s cooldown | 10 req/min | 60 req/session | 512 max output tokens | injection filter.",
            Foreground = Ink,
            FontSize = 11,
            TextWrapping = TextWrapping.Wrap,
        });
        return WrapCard(stack);
    }

    private static Border WrapCard(Control child) => new()
    {
        Background = BgCard,
        BorderBrush = BorderHi,
        BorderThickness = new Thickness(1),
        CornerRadius = new CornerRadius(4),
        Padding = new Thickness(14, 10),
        Child = child,
    };

    private static TextBlock MakeSectionHeading(string text) => new()
    {
        Text = text,
        Foreground = Gold,
        FontWeight = FontWeight.Bold,
        FontSize = 12,
    };

    private static TextBox MakeReadOnlyBox() => new()
    {
        IsReadOnly = true,
        Background = BgHeader,
        Foreground = BrightInk,
        BorderBrush = BorderLo,
        BorderThickness = new Thickness(1),
        FontSize = 12,
        Padding = new Thickness(8, 5),
        VerticalContentAlignment = VerticalAlignment.Center,
    };

    private static TextBox MakeKeyBox(string watermark) => new()
    {
        Watermark = watermark,
        Background = BgHeader,
        Foreground = BrightInk,
        BorderBrush = BorderLo,
        BorderThickness = new Thickness(1),
        FontSize = 12,
        Padding = new Thickness(8, 5),
        VerticalContentAlignment = VerticalAlignment.Center,
    };

    private static TextBlock MakeStatusLabel(string text) => new()
    {
        Text = text,
        Foreground = Ink,
        FontSize = 11,
        TextWrapping = TextWrapping.Wrap,
    };

    private static Button MakeYellowButton(string text, bool highlighted) => new()
    {
        Content = text,
        Background = highlighted ? Gold : GoldDim,
        Foreground = Black,
        BorderBrush = BgDeep,
        BorderThickness = new Thickness(1),
        FontWeight = FontWeight.Bold,
        FontSize = 11,
        HorizontalAlignment = HorizontalAlignment.Stretch,
        HorizontalContentAlignment = HorizontalAlignment.Center,
        Padding = new Thickness(8, 5),
    };

    private void WireEvents()
    {
        _txtToggleOverlayHotkey.KeyDown += OnHotkeyKeyDown;
        _txtToggleLockHotkey.KeyDown += OnHotkeyKeyDown;
        _sliderOpacity.PropertyChanged += OnOpacitySliderPropertyChanged;
        _cmbProvider.SelectionChanged += OnProviderSelectionChanged;
        _numTimeoutSeconds.ValueChanged += OnTimeoutValueChanged;
    }

    private void LoadOverlaySettingsIntoUi()
    {
        _suppressOverlayChange = true;
        try
        {
            LinuxOverlaySettings current = _overlaySettingsStore.Current;
            _captureTarget = HotkeyCaptureTarget.None;
            _txtToggleOverlayHotkey.Text = current.ToggleOverlayHotkey.FormatDisplay();
            _txtToggleLockHotkey.Text = current.ToggleLockHotkey.FormatDisplay();
            int pct = Math.Clamp((int)Math.Round(current.Opacity * 100.0), 20, 100);
            _sliderOpacity.Value = pct;
            _lblOpacityPct.Text = pct.ToString(CultureInfo.InvariantCulture) + "%";
        }
        finally
        {
            _suppressOverlayChange = false;
        }
    }

    private void LoadProviderSelection()
    {
        _suppressProviderChange = true;
        try
        {
            _cmbProvider.SelectedIndex = _chatService.ActiveProvider == LlmProvider.Groq ? 1 : 0;
            _numTimeoutSeconds.Value = LinuxApiKeyStore.ClampTimeoutSeconds(_chatService.RequestTimeoutSeconds);
        }
        finally
        {
            _suppressProviderChange = false;
        }
    }

    private void LoadKeyIntoUi(LlmProvider provider, TextBox target, TextBlock statusLabel)
    {
        ApiKeyLookupResult result = _keyStore.GetApiKeyWithSource(provider);
        target.Text = result.Key ?? string.Empty;

        string fileName = provider == LlmProvider.Groq ? LinuxApiKeyStore.GroqKeyFileName : LinuxApiKeyStore.KeyFileName;
        string envName = provider == LlmProvider.Groq ? LinuxApiKeyStore.GroqEnvVarName : LinuxApiKeyStore.EnvVarName;

        statusLabel.Text = result.Source switch
        {
            ApiKeySource.TextFile => $"Loaded from {fileName} (also sealed to AES-256-GCM store)",
            ApiKeySource.ProtectedStore => "Loaded from encrypted store (AES-256-GCM, chmod 0600)",
            ApiKeySource.EnvironmentVariable => $"Loaded from {envName} environment variable",
            _ => "Not configured",
        };
        statusLabel.Foreground = string.IsNullOrEmpty(result.Key) ? GoldDim : Accent;
    }

    private void OnSetOverlayHotkeyClick(object? sender, RoutedEventArgs e) =>
        BeginCapture(HotkeyCaptureTarget.ToggleOverlay);

    private void OnSetLockHotkeyClick(object? sender, RoutedEventArgs e) =>
        BeginCapture(HotkeyCaptureTarget.ToggleLock);

    private void OnResetOverlayHotkeyClick(object? sender, RoutedEventArgs e) =>
        ApplyHotkeyChange(HotkeyCaptureTarget.ToggleOverlay, LinuxHotkeyBinding.DefaultToggleOverlay);

    private void OnResetLockHotkeyClick(object? sender, RoutedEventArgs e) =>
        ApplyHotkeyChange(HotkeyCaptureTarget.ToggleLock, LinuxHotkeyBinding.DefaultToggleLock);

    private void BeginCapture(HotkeyCaptureTarget target)
    {
        _captureTarget = target;
        LinuxOverlaySettings current = _overlaySettingsStore.Current;
        if (target == HotkeyCaptureTarget.ToggleOverlay)
        {
            _txtToggleOverlayHotkey.Text = CapturePrompt;
            _txtToggleLockHotkey.Text = current.ToggleLockHotkey.FormatDisplay();
            _txtToggleOverlayHotkey.Focus();
            _lblHotkeyStatus.Text = "Listening for new Toggle Overlay hotkey (press Esc to cancel)...";
        }
        else
        {
            _txtToggleLockHotkey.Text = CapturePrompt;
            _txtToggleOverlayHotkey.Text = current.ToggleOverlayHotkey.FormatDisplay();
            _txtToggleLockHotkey.Focus();
            _lblHotkeyStatus.Text = "Listening for new Lock / Unlock Overlay hotkey (press Esc to cancel)...";
        }

        _lblHotkeyStatus.Foreground = Gold;
    }

    private void OnHotkeyKeyDown(object? sender, KeyEventArgs e)
    {
        if (_captureTarget == HotkeyCaptureTarget.None)
        {
            return;
        }

        e.Handled = true;
        if (e.Key == Key.Escape)
        {
            _captureTarget = HotkeyCaptureTarget.None;
            LoadOverlaySettingsIntoUi();
            _lblHotkeyStatus.Text = "Hotkey change canceled.";
            _lblHotkeyStatus.Foreground = Ink;
            return;
        }

        if (LinuxHotkeyBinding.IsModifierOnlyKey(e.Key))
        {
            return;
        }

        HotkeyCaptureTarget target = _captureTarget;
        _captureTarget = HotkeyCaptureTarget.None;
        ApplyHotkeyChange(target, new LinuxHotkeyBinding(e.KeyModifiers, e.Key));
    }

    private void ApplyHotkeyChange(HotkeyCaptureTarget target, LinuxHotkeyBinding candidate)
    {
        LinuxOverlaySettings current = _overlaySettingsStore.Current;
        LinuxOverlaySettings updated = target == HotkeyCaptureTarget.ToggleOverlay
            ? current with { ToggleOverlayHotkey = candidate }
            : current with { ToggleLockHotkey = candidate };

        if (updated.ToggleOverlayHotkey == updated.ToggleLockHotkey)
        {
            LoadOverlaySettingsIntoUi();
            _lblHotkeyStatus.Text = "Cannot assign the same hotkey to both Toggle Overlay and Lock Overlay.";
            _lblHotkeyStatus.Foreground = Gold;
            return;
        }

        try
        {
            _overlaySettingsStore.Save(updated);
            LoadOverlaySettingsIntoUi();
            _lblHotkeyStatus.Text = string.Create(
                CultureInfo.InvariantCulture,
                $"Saved: Overlay={updated.ToggleOverlayHotkey.FormatDisplay()}, Lock={updated.ToggleLockHotkey.FormatDisplay()}, Opacity={(int)Math.Round(updated.Opacity * 100)}%.");
            _lblHotkeyStatus.Foreground = Accent;
            SettingsUpdated?.Invoke(this, EventArgs.Empty);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException)
        {
            LoadOverlaySettingsIntoUi();
            _lblHotkeyStatus.Text = "Failed to save hotkey: " + ex.Message;
            _lblHotkeyStatus.Foreground = Gold;
        }
    }

    private void OnOpacitySliderPropertyChanged(object? sender, AvaloniaPropertyChangedEventArgs e)
    {
        if (e.Property != Slider.ValueProperty)
        {
            return;
        }

        int pct = Math.Clamp((int)Math.Round(_sliderOpacity.Value), 20, 100);
        _lblOpacityPct.Text = pct.ToString(CultureInfo.InvariantCulture) + "%";
        if (_suppressOverlayChange)
        {
            return;
        }

        try
        {
            LinuxOverlaySettings updated = _overlaySettingsStore.Current with { Opacity = pct / 100.0 };
            _overlaySettingsStore.Save(updated);
            _lblHotkeyStatus.Text = string.Create(CultureInfo.InvariantCulture, $"Overlay opacity set to {pct}%.");
            _lblHotkeyStatus.Foreground = Accent;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _lblHotkeyStatus.Text = "Failed to save opacity: " + ex.Message;
            _lblHotkeyStatus.Foreground = Gold;
        }
    }

    private void OnProviderSelectionChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (_suppressProviderChange)
        {
            return;
        }

        LlmProvider provider = _cmbProvider.SelectedIndex == 1 ? LlmProvider.Groq : LlmProvider.Gemini;
        _chatService.SetActiveProvider(provider);
        SettingsUpdated?.Invoke(this, EventArgs.Empty);
    }

    private void OnTimeoutValueChanged(object? sender, NumericUpDownValueChangedEventArgs e)
    {
        if (_suppressProviderChange || e.NewValue is null)
        {
            return;
        }

        int seconds = (int)decimal.Round(e.NewValue.Value, MidpointRounding.AwayFromZero);
        _chatService.SetRequestTimeoutSeconds(seconds);
    }

    private void OnSaveGeminiClick(object? sender, RoutedEventArgs e) =>
        SaveKey(LlmProvider.Gemini, _txtGeminiKey.Text, _lblGeminiSource);

    private void OnClearGeminiClick(object? sender, RoutedEventArgs e) =>
        ClearKey(LlmProvider.Gemini, _txtGeminiKey, _lblGeminiSource);

    private void OnSaveGroqClick(object? sender, RoutedEventArgs e) =>
        SaveKey(LlmProvider.Groq, _txtGroqKey.Text, _lblGroqSource);

    private void OnClearGroqClick(object? sender, RoutedEventArgs e) =>
        ClearKey(LlmProvider.Groq, _txtGroqKey, _lblGroqSource);

    private void SaveKey(LlmProvider provider, string? rawText, TextBlock statusLabel)
    {
        string? parsed = LinuxApiKeyStore.ParseKeyFromText(rawText);
        if (string.IsNullOrWhiteSpace(parsed))
        {
            statusLabel.Text = "Invalid or empty key (must be at least 10 characters).";
            statusLabel.Foreground = Gold;
            return;
        }

        _keyStore.SaveProtectedKey(provider, parsed);
        statusLabel.Text = "Saved & sealed with AES-256-GCM (chmod 0600).";
        statusLabel.Foreground = Accent;
        SettingsUpdated?.Invoke(this, EventArgs.Empty);
    }

    private void ClearKey(LlmProvider provider, TextBox textBox, TextBlock statusLabel)
    {
        _keyStore.DeleteProtectedKey(provider);
        textBox.Text = string.Empty;
        statusLabel.Text = "Cleared encrypted key (if a .txt file or env var exists, remove it too).";
        statusLabel.Foreground = GoldDim;
        SettingsUpdated?.Invoke(this, EventArgs.Empty);
    }
}

