using System;
using System.Globalization;
using System.Threading;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using BorderlandsItemPoolHelper.App.Linux.Chat;
using BorderlandsItemPoolHelper.Core;
using Microsoft.Extensions.Logging;

namespace BorderlandsItemPoolHelper.App.Linux.Views;

public sealed class ChatTabView : UserControl
{
    private const string WelcomeMessage =
        "ECHO-NET TERMINAL ONLINE.\n\n" +
        "Welcome to the ECHO-AI Borderlands 2 loot-pool assistant. Ask about dedicated drop sources, " +
        "bosses, drop rates, DLC gear, or builds.\n" +
        "Loot-pool questions are grounded against the local SQLite database.\n\n" +
        "Example: \"Where can I farm the Unkempt Harold?\"\n\n";

    private const int ThinkingTimerIntervalMs = 350;

    private static readonly IBrush ColorHeaderBg = Brush.Parse("#183242");
    private static readonly IBrush ColorPanelBg = Brush.Parse("#122633");
    private static readonly IBrush ColorDeepBg = Brush.Parse("#0B161E");
    private static readonly IBrush ColorAccent = Brush.Parse("#3887A4");
    private static readonly IBrush ColorAccentDim = Brush.Parse("#35657E");
    private static readonly IBrush ColorHighlight = Brush.Parse("#63C5E8");
    private static readonly IBrush ColorYellow = Brush.Parse("#FFCC00");
    private static readonly IBrush ColorYellowDim = Brush.Parse("#D4BC19");
    private static readonly IBrush ColorDarkText = Brush.Parse("#101820");
    private static readonly IBrush ColorText = Brush.Parse("#E6F4FA");
    private static readonly IBrush ColorMutedText = Brush.Parse("#B8D8E8");

    private readonly LinuxChatService _chatService;
    private readonly ILocationProvider _locationProvider;
    private readonly ILogger<ChatTabView> _logger;

    private readonly TextBlock _modelLabel;
    private readonly TextBlock _statusLabel;
    private readonly TextBox _transcriptBox;
    private readonly Border _thinkingBorder;
    private readonly TextBlock _thinkingText;
    private readonly TextBox _inputBox;
    private readonly Button _sendButton;
    private readonly Button _clearButton;
    private readonly DispatcherTimer _thinkingTimer;

    private bool _isBusy;
    private int _thinkingFrame;
    private bool _attached;
    private CancellationTokenSource? _activeRequestCts;

    public ChatTabView(
        LinuxChatService chatService,
        ILocationProvider locationProvider,
        ILogger<ChatTabView> logger)
    {
        _chatService = chatService ?? throw new ArgumentNullException(nameof(chatService));
        _locationProvider = locationProvider ?? throw new ArgumentNullException(nameof(locationProvider));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));

        _modelLabel = new TextBlock
        {
            FontSize = 14,
            FontWeight = FontWeight.Bold,
            Foreground = ColorHighlight,
            VerticalAlignment = VerticalAlignment.Center,
        };

        _statusLabel = new TextBlock
        {
            FontSize = 11,
            FontWeight = FontWeight.SemiBold,
            Foreground = ColorMutedText,
            VerticalAlignment = VerticalAlignment.Center,
            HorizontalAlignment = HorizontalAlignment.Right,
        };

        var headerGrid = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("*,Auto"),
        };
        headerGrid.Children.Add(_modelLabel);
        Grid.SetColumn(_statusLabel, 1);
        headerGrid.Children.Add(_statusLabel);

        var headerBar = new Border
        {
            Background = ColorHeaderBg,
            BorderBrush = ColorAccent,
            BorderThickness = new Thickness(0, 0, 0, 2),
            Padding = new Thickness(12, 8),
            Child = headerGrid,
        };

        _transcriptBox = new TextBox
        {
            IsReadOnly = true,
            AcceptsReturn = true,
            TextWrapping = TextWrapping.Wrap,
            Background = ColorPanelBg,
            Foreground = ColorText,
            BorderThickness = new Thickness(0),
            FontSize = 13,
            Padding = new Thickness(12),
            Text = WelcomeMessage,
        };

        _thinkingText = new TextBlock
        {
            Text = "ECHO-AI IS THINKING.",
            Foreground = ColorYellow,
            FontWeight = FontWeight.Bold,
            FontSize = 12,
            VerticalAlignment = VerticalAlignment.Center,
        };

        _thinkingBorder = new Border
        {
            IsVisible = false,
            Background = ColorDeepBg,
            BorderBrush = ColorYellow,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(3),
            Padding = new Thickness(10, 5),
            Margin = new Thickness(12, 0, 12, 6),
            HorizontalAlignment = HorizontalAlignment.Left,
            Child = _thinkingText,
        };

        _thinkingTimer = new DispatcherTimer
        {
            Interval = TimeSpan.FromMilliseconds(ThinkingTimerIntervalMs),
        };
        _thinkingTimer.Tick += OnThinkingTick;

        _inputBox = new TextBox
        {
            Watermark = "Ask about Borderlands 2 loot pools, bosses, drop rates, builds...",
            MaxLength = ChatGuardrails.MaxPromptLength,
            AcceptsReturn = false,
            TextWrapping = TextWrapping.NoWrap,
            Background = ColorPanelBg,
            Foreground = ColorText,
            BorderBrush = ColorAccentDim,
            BorderThickness = new Thickness(1),
            FontSize = 13,
            Padding = new Thickness(8, 6),
            VerticalAlignment = VerticalAlignment.Center,
        };
        _inputBox.KeyDown += OnInputKeyDown;

        _sendButton = new Button
        {
            Content = "SEND",
            Background = ColorYellow,
            Foreground = ColorDarkText,
            BorderBrush = ColorDeepBg,
            BorderThickness = new Thickness(1),
            FontWeight = FontWeight.Bold,
            FontSize = 12,
            Padding = new Thickness(16, 6),
            MinWidth = 84,
            HorizontalContentAlignment = HorizontalAlignment.Center,
        };
        _sendButton.Click += OnSendClick;

        _clearButton = new Button
        {
            Content = "CLEAR",
            Background = ColorYellowDim,
            Foreground = ColorDarkText,
            BorderBrush = ColorDeepBg,
            BorderThickness = new Thickness(1),
            FontWeight = FontWeight.Bold,
            FontSize = 12,
            Padding = new Thickness(14, 6),
            MinWidth = 80,
            HorizontalContentAlignment = HorizontalAlignment.Center,
        };
        _clearButton.Click += OnClearClick;

        var inputGrid = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("*,Auto,Auto"),
            ColumnSpacing = 8,
        };
        inputGrid.Children.Add(_inputBox);
        Grid.SetColumn(_sendButton, 1);
        inputGrid.Children.Add(_sendButton);
        Grid.SetColumn(_clearButton, 2);
        inputGrid.Children.Add(_clearButton);

        var inputBar = new Border
        {
            Background = ColorDeepBg,
            BorderBrush = ColorAccent,
            BorderThickness = new Thickness(0, 2, 0, 0),
            Padding = new Thickness(12, 10),
            Child = inputGrid,
        };

        var centerGrid = new Grid
        {
            RowDefinitions = new RowDefinitions("*,Auto"),
            Background = ColorPanelBg,
        };
        centerGrid.Children.Add(_transcriptBox);
        Grid.SetRow(_thinkingBorder, 1);
        centerGrid.Children.Add(_thinkingBorder);

        var rootGrid = new Grid
        {
            RowDefinitions = new RowDefinitions("Auto,*,Auto"),
            Background = ColorPanelBg,
        };
        rootGrid.Children.Add(headerBar);
        Grid.SetRow(centerGrid, 1);
        rootGrid.Children.Add(centerGrid);
        Grid.SetRow(inputBar, 2);
        rootGrid.Children.Add(inputBar);

        Content = rootGrid;

        _chatService.ActiveProviderChanged += OnActiveProviderChanged;
        _attached = true;
        RefreshHeader();
    }

    public void RefreshHeader()
    {
        if (!Dispatcher.UIThread.CheckAccess())
        {
            Dispatcher.UIThread.Post(RefreshHeader);
            return;
        }

        string modelName = string.IsNullOrWhiteSpace(_chatService.ModelName)
            ? "ECHO-AI"
            : _chatService.ModelName;
        _modelLabel.Text = "ECHO-AI // " + modelName;

        string keyState = _chatService.IsApiKeyConfigured ? "READY" : "MISSING";
        _statusLabel.Text = string.Create(
            CultureInfo.InvariantCulture,
            $"REMAINING: {_chatService.RemainingSessionRequests}/{_chatService.MaxSessionRequests} | KEY: {keyState}");
        _statusLabel.Foreground = _chatService.IsApiKeyConfigured ? ColorMutedText : ColorYellow;
    }

    public void Detach()
    {
        if (!_attached)
        {
            return;
        }

        _attached = false;
        _chatService.ActiveProviderChanged -= OnActiveProviderChanged;
        _thinkingTimer.Stop();
        _thinkingTimer.Tick -= OnThinkingTick;
        _inputBox.KeyDown -= OnInputKeyDown;
        _sendButton.Click -= OnSendClick;
        _clearButton.Click -= OnClearClick;

        try
        {
            _activeRequestCts?.Cancel();
            _activeRequestCts?.Dispose();
        }
        catch (ObjectDisposedException)
        {
        }
    }

    private void OnActiveProviderChanged(object? sender, LlmProvider provider) => RefreshHeader();

    private void OnThinkingTick(object? sender, EventArgs e)
    {
        _thinkingFrame = (_thinkingFrame + 1) % 3;
        _thinkingText.Text = _thinkingFrame switch
        {
            0 => "ECHO-AI IS THINKING.",
            1 => "ECHO-AI IS THINKING..",
            _ => "ECHO-AI IS THINKING...",
        };
    }

    private void OnInputKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.Return && e.KeyModifiers == KeyModifiers.None)
        {
            e.Handled = true;
            _ = SendCurrentPromptAsync();
        }
    }

    private void OnSendClick(object? sender, RoutedEventArgs e) => _ = SendCurrentPromptAsync();

    private void OnClearClick(object? sender, RoutedEventArgs e)
    {
        if (_isBusy)
        {
            return;
        }

        _chatService.ClearHistory();
        _transcriptBox.Text = WelcomeMessage;
        RefreshHeader();
    }

    private async Task SendCurrentPromptAsync()
    {
        if (_isBusy)
        {
            return;
        }

        string prompt = _inputBox.Text?.Trim() ?? string.Empty;
        if (prompt.Length == 0)
        {
            return;
        }

        _inputBox.Text = string.Empty;
        AppendLine($"YOU: {prompt}");
        SetBusy(true);

        _activeRequestCts?.Dispose();
        _activeRequestCts = new CancellationTokenSource();

        try
        {
            ChatReply reply = await _chatService
                .AskAsync(prompt, _locationProvider.CurrentMapCode, _activeRequestCts.Token)
                .ConfigureAwait(true);

            string tag = reply.Success
                ? (reply.MatchedDbRows > 0
                    ? $"ECHO-AI [DB:{reply.MatchedDbRows.ToString(CultureInfo.InvariantCulture)}]"
                    : "ECHO-AI")
                : "ECHO-AI [NOTICE]";
            AppendLine($"{tag}: {reply.Text}");
        }
        catch (OperationCanceledException)
        {
            AppendLine("ECHO-AI [NOTICE]: Request was canceled.");
        }
        catch (Exception ex)
        {
#pragma warning disable CA1848
            _logger.LogError(ex, "ECHO-AI request failed.");
#pragma warning restore CA1848
            AppendLine($"ECHO-AI [ERROR]: {ex.Message}");
        }
        finally
        {
            SetBusy(false);
            RefreshHeader();
        }
    }

    private void SetBusy(bool busy)
    {
        _isBusy = busy;
        _sendButton.IsEnabled = !busy;
        _inputBox.IsEnabled = !busy;
        _clearButton.IsEnabled = !busy;
        _thinkingBorder.IsVisible = busy;
        if (busy)
        {
            _thinkingFrame = 0;
            _thinkingText.Text = "ECHO-AI IS THINKING.";
            _thinkingTimer.Start();
        }
        else
        {
            _thinkingTimer.Stop();
            _inputBox.Focus();
        }
    }

    private void AppendLine(string line)
    {
        string existing = _transcriptBox.Text ?? string.Empty;
        _transcriptBox.Text = existing + line + "\n\n";
        _transcriptBox.CaretIndex = _transcriptBox.Text.Length;
    }
}

