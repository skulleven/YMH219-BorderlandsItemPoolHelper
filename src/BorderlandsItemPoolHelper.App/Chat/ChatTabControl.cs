using System;
using System.Drawing;
using System.Globalization;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using BorderlandsItemPoolHelper.App.Theme;
using BorderlandsItemPoolHelper.Core;
using DevExpress.Utils;
using DevExpress.XtraEditors;
using DevExpress.XtraEditors.Controls;

namespace BorderlandsItemPoolHelper.App.Chat;

public sealed class ChatTabControl : XtraUserControl
{
    private readonly GeminiChatService _chatService;
    private readonly ILocationProvider _locationProvider;

    private readonly EchoPanelControl _topBar;
    private readonly LabelControl _lblTitle;
    private readonly LabelControl _lblQuota;
    private readonly SimpleButton _btnClearChat;
    private readonly EchoPanelControl _transcriptFrame;
    private readonly MemoEdit _txtTranscript;
    private readonly Panel _waitingBanner;
    private readonly LabelControl _lblWaiting;
    private readonly System.Windows.Forms.Timer _waitingTimer;
    private readonly EchoPanelControl _inputBar;
    private readonly TextEdit _txtPrompt;
    private readonly LabelControl _lblCharCount;
    private readonly SimpleButton _btnSend;

    private int _waitingDotCount;
    private bool _sending;

    public ChatTabControl(GeminiChatService chatService, ILocationProvider locationProvider)
    {
        _chatService = chatService ?? throw new ArgumentNullException(nameof(chatService));
        _locationProvider = locationProvider ?? throw new ArgumentNullException(nameof(locationProvider));

        SuspendLayout();
        BackColor = BorderlandsTheme.EchoDarker;
        ForeColor = BorderlandsTheme.TextPrimary;
        Dock = DockStyle.Fill;
        Name = nameof(ChatTabControl);

        _topBar = CreateTopBar(out _lblTitle, out _lblQuota, out _btnClearChat);
        _transcriptFrame = CreateTranscriptFrame(out _txtTranscript);
        _waitingBanner = CreateWaitingBanner(out _lblWaiting);
        _waitingTimer = new System.Windows.Forms.Timer { Interval = 350 };
        _waitingTimer.Tick += OnWaitingTimerTick;
        _inputBar = CreateInputBar(out _txtPrompt, out _lblCharCount, out _btnSend);

        Panel topSpacer = new() { Dock = DockStyle.Top, Height = 8, BackColor = Color.Transparent };
        Panel bottomSpacer = new() { Dock = DockStyle.Bottom, Height = 8, BackColor = Color.Transparent };

        Controls.Add(_transcriptFrame);
        Controls.Add(_waitingBanner);
        Controls.Add(bottomSpacer);
        Controls.Add(_inputBar);
        Controls.Add(topSpacer);
        Controls.Add(_topBar);

        ResumeLayout(performLayout: true);

        _chatService.ActiveProviderChanged += OnActiveProviderChanged;
        UpdateQuotaLabel(_chatService.RemainingSessionRequests);
        WriteWelcomeMessage();
        UpdateCharCount();
    }

    private void OnActiveProviderChanged(object? sender, LlmProvider provider)
    {
        if (IsDisposed || Disposing)
        {
            return;
        }

        _lblTitle.Text = $"ECHO-AI // BL2 LOOT ASSISTANT ({_chatService.ModelName.ToUpperInvariant()})";
        WriteWelcomeMessage();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _chatService.ActiveProviderChanged -= OnActiveProviderChanged;
            _waitingTimer.Stop();
            _waitingTimer.Tick -= OnWaitingTimerTick;
            _waitingTimer.Dispose();
            _btnClearChat.Click -= OnClearChatClick;
            _btnSend.Click -= OnSendClick;
            _txtPrompt.EditValueChanged -= OnPromptTextChanged;
            _txtPrompt.KeyDown -= OnPromptKeyDown;
        }

        base.Dispose(disposing);
    }

    private EchoPanelControl CreateTopBar(out LabelControl title, out LabelControl quota, out SimpleButton clearButton)
    {
        var bar = new EchoPanelControl
        {
            Dock = DockStyle.Top,
            Height = 54,
            GradientTop = BorderlandsTheme.EchoCyan,
            GradientBottom = BorderlandsTheme.EchoTeal,
            ChamferSize = 10,
            Padding = new Padding(12, 8, 12, 8),
            Name = "_chatTopBar",
        };

        title = new LabelControl
        {
            Text = $"ECHO-AI // BL2 LOOT ASSISTANT ({_chatService.ModelName.ToUpperInvariant()})",
            Dock = DockStyle.Left,
            AutoSizeMode = LabelAutoSizeMode.Horizontal,
            Padding = new Padding(0, 8, 12, 0),
            Name = "_lblChatTitle",
        };
        title.Appearance.Font = BorderlandsTheme.CreateDisplayFont(12F, FontStyle.Bold);
        title.Appearance.ForeColor = BorderlandsTheme.TextPrimary;
        title.Appearance.Options.UseFont = true;
        title.Appearance.Options.UseForeColor = true;

        quota = new LabelControl
        {
            Dock = DockStyle.Right,
            Width = 132,
            AutoSizeMode = LabelAutoSizeMode.None,
            Name = "_lblChatQuota",
        };
        quota.Appearance.Font = BorderlandsTheme.CreateBodyFont(8.5F, FontStyle.Bold);
        quota.Appearance.ForeColor = BorderlandsTheme.AccentYellow;
        quota.Appearance.TextOptions.HAlignment = HorzAlignment.Far;
        quota.Appearance.TextOptions.VAlignment = VertAlignment.Center;
        quota.Appearance.Options.UseFont = true;
        quota.Appearance.Options.UseForeColor = true;
        quota.Appearance.Options.UseTextOptions = true;

        clearButton = new SimpleButton
        {
            Text = "CLEAR CHAT",
            Width = 102,
            Dock = DockStyle.Right,
            Name = "_btnClearChat",
        };
        BorderlandsTheme.ApplyButtonStyle(clearButton, highlighted: false);
        clearButton.Click += OnClearChatClick;

        Panel spacer = new() { Dock = DockStyle.Right, Width = 10, BackColor = Color.Transparent };

        bar.Controls.Add(title);
        bar.Controls.Add(quota);
        bar.Controls.Add(spacer);
        bar.Controls.Add(clearButton);
        return bar;
    }

    private static EchoPanelControl CreateTranscriptFrame(out MemoEdit transcript)
    {
        var frame = new EchoPanelControl
        {
            Dock = DockStyle.Fill,
            GradientTop = BorderlandsTheme.EchoTeal,
            GradientBottom = BorderlandsTheme.EchoDeep,
            ChamferSize = 12,
            ShowScanlines = false,
            Padding = new Padding(8),
            Name = "_transcriptFrame",
        };

        transcript = new MemoEdit
        {
            Dock = DockStyle.Fill,
            Name = "_txtTranscript",
        };
        transcript.Properties.ReadOnly = true;
        transcript.Properties.ScrollBars = ScrollBars.Vertical;
        transcript.Properties.WordWrap = true;
        transcript.Properties.BorderStyle = BorderStyles.NoBorder;
        transcript.Properties.Appearance.BackColor = BorderlandsTheme.EchoDeep;
        transcript.Properties.Appearance.ForeColor = BorderlandsTheme.TextPrimary;
        transcript.Properties.Appearance.Font = BorderlandsTheme.CreateBodyFont(9.5F);
        transcript.Properties.Appearance.Options.UseBackColor = true;
        transcript.Properties.Appearance.Options.UseForeColor = true;
        transcript.Properties.Appearance.Options.UseFont = true;
        transcript.Properties.AppearanceReadOnly.BackColor = BorderlandsTheme.EchoDeep;
        transcript.Properties.AppearanceReadOnly.ForeColor = BorderlandsTheme.TextPrimary;
        transcript.Properties.AppearanceReadOnly.Options.UseBackColor = true;
        transcript.Properties.AppearanceReadOnly.Options.UseForeColor = true;

        frame.Controls.Add(transcript);
        return frame;
    }

    private static Panel CreateWaitingBanner(out LabelControl waitingLabel)
    {
        var banner = new Panel
        {
            Dock = DockStyle.Bottom,
            Height = 28,
            BackColor = BorderlandsTheme.EchoDarker,
            Padding = new Padding(12, 4, 12, 4),
            Visible = false,
            Name = "_waitingBanner",
        };

        waitingLabel = new LabelControl
        {
            Dock = DockStyle.Fill,
            AutoSizeMode = LabelAutoSizeMode.None,
            Text = "ECHO-AI IS THINKING...  (CONSULTING LOOT DB & GEMINI)",
            Name = "_lblWaiting",
        };
        waitingLabel.Appearance.Font = BorderlandsTheme.CreateDisplayFont(10F, FontStyle.Bold);
        waitingLabel.Appearance.ForeColor = BorderlandsTheme.AccentYellow;
        waitingLabel.Appearance.TextOptions.HAlignment = HorzAlignment.Near;
        waitingLabel.Appearance.TextOptions.VAlignment = VertAlignment.Center;
        waitingLabel.Appearance.Options.UseFont = true;
        waitingLabel.Appearance.Options.UseForeColor = true;
        waitingLabel.Appearance.Options.UseTextOptions = true;

        banner.Controls.Add(waitingLabel);
        return banner;
    }

    private void OnWaitingTimerTick(object? sender, EventArgs e)
    {
        _waitingDotCount = (_waitingDotCount % 3) + 1;
        string providerTag = _chatService.ActiveProvider == LlmProvider.Groq ? "GROQ" : "GEMINI";
        _lblWaiting.Text = $"ECHO-AI IS THINKING{new string('.', _waitingDotCount)}  (CONSULTING LOOT DB & {providerTag})";
    }

    private void SetWaitingState(bool waiting)
    {
        if (waiting)
        {
            _waitingDotCount = 1;
            string providerTag = _chatService.ActiveProvider == LlmProvider.Groq ? "GROQ" : "GEMINI";
            _lblWaiting.Text = $"ECHO-AI IS THINKING.  (CONSULTING LOOT DB & {providerTag})";
            _waitingBanner.Visible = true;
            _waitingTimer.Start();
        }
        else
        {
            _waitingTimer.Stop();
            _waitingBanner.Visible = false;
        }

        _btnSend.Enabled = !waiting;
        _btnSend.Text = waiting ? "WAIT..." : "SEND";
        _txtPrompt.Enabled = !waiting;
    }

    private EchoPanelControl CreateInputBar(out TextEdit prompt, out LabelControl charCount, out SimpleButton sendButton)
    {
        var bar = new EchoPanelControl
        {
            Dock = DockStyle.Bottom,
            Height = 58,
            GradientTop = BorderlandsTheme.EchoCyan,
            GradientBottom = BorderlandsTheme.EchoTeal,
            ChamferSize = 10,
            Padding = new Padding(12, 10, 12, 10),
            Name = "_chatInputBar",
        };

        prompt = new TextEdit
        {
            Dock = DockStyle.Fill,
            Name = "_txtPrompt",
        };
        BorderlandsTheme.ApplyTextEditStyle(prompt, "ASK ABOUT BL2 LOOT POOLS, BOSSES, OR BUILDS...");
        prompt.Properties.MaxLength = ChatGuardrails.MaxPromptLength;
        prompt.EditValueChanged += OnPromptTextChanged;
        prompt.KeyDown += OnPromptKeyDown;

        charCount = new LabelControl
        {
            Width = 54,
            Dock = DockStyle.Right,
            AutoSizeMode = LabelAutoSizeMode.None,
            Name = "_lblCharCount",
        };
        charCount.Appearance.Font = BorderlandsTheme.CreateBodyFont(8.5F, FontStyle.Bold);
        charCount.Appearance.ForeColor = BorderlandsTheme.TextMuted;
        charCount.Appearance.TextOptions.HAlignment = HorzAlignment.Center;
        charCount.Appearance.TextOptions.VAlignment = VertAlignment.Center;
        charCount.Appearance.Options.UseFont = true;
        charCount.Appearance.Options.UseForeColor = true;
        charCount.Appearance.Options.UseTextOptions = true;

        sendButton = new SimpleButton
        {
            Text = "SEND",
            Width = 96,
            Dock = DockStyle.Right,
            Name = "_btnSend",
        };
        BorderlandsTheme.ApplyButtonStyle(sendButton, highlighted: true);
        sendButton.Click += OnSendClick;

        Panel spacer = new() { Dock = DockStyle.Right, Width = 8, BackColor = Color.Transparent };

        bar.Controls.Add(prompt);
        bar.Controls.Add(charCount);
        bar.Controls.Add(spacer);
        bar.Controls.Add(sendButton);
        return bar;
    }

    private void WriteWelcomeMessage()
    {
        string welcome =
            "ECHO-AI ONLINE // BORDERLANDS 2 LOOT & STRATEGY ASSISTANT" + Environment.NewLine +
            "---------------------------------------------------------" + Environment.NewLine +
            "Ask about Borderlands 2 loot pools, drop chances, bosses, weapons, or builds." + Environment.NewLine +
            "Loot pool answers are grounded directly in the local SQLite database." + Environment.NewLine;

        if (!_chatService.IsApiKeyConfigured)
        {
            string keyFile = _chatService.ActiveProvider == LlmProvider.Groq
                ? GeminiApiKeyStore.GroqKeyFileName
                : GeminiApiKeyStore.KeyFileName;
            welcome += Environment.NewLine +
                "[!] NO API KEY CONFIGURED FOR ACTIVE SERVICE." + Environment.NewLine +
                $"Open the SETTINGS tab to enter your key, or place it in '{keyFile}'." + Environment.NewLine +
                "Your key is sealed with Windows DPAPI and never included in builds." + Environment.NewLine;
        }

        _txtTranscript.Text = welcome;
        ScrollTranscriptToEnd();
    }

    private void OnPromptTextChanged(object? sender, EventArgs e) => UpdateCharCount();

    private void UpdateCharCount()
    {
        int len = _txtPrompt.Text?.Length ?? 0;
        _lblCharCount.Text = $"{len.ToString(CultureInfo.InvariantCulture)}/{ChatGuardrails.MaxPromptLength.ToString(CultureInfo.InvariantCulture)}";
    }

    private void UpdateQuotaLabel(int remaining)
    {
        _lblQuota.Text = $"QUOTA: {remaining.ToString(CultureInfo.InvariantCulture)}/{_chatService.MaxSessionRequests.ToString(CultureInfo.InvariantCulture)}";
    }

    private void OnPromptKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.KeyCode == Keys.Enter && !e.Shift && !e.Control && !e.Alt)
        {
            e.Handled = true;
            e.SuppressKeyPress = true;
            _ = SendAsync();
        }
    }

    private void OnSendClick(object? sender, EventArgs e) => _ = SendAsync();

    private void OnClearChatClick(object? sender, EventArgs e)
    {
        if (_sending)
        {
            return;
        }

        _chatService.ClearHistory();
        WriteWelcomeMessage();
        _txtPrompt.Focus();
    }

    private async Task SendAsync()
    {
        if (_sending)
        {
            return;
        }

        string prompt = (_txtPrompt.Text ?? string.Empty).Trim();
        if (prompt.Length == 0)
        {
            return;
        }

        _sending = true;
        SetWaitingState(true);

        try
        {
            AppendMessage($"YOU: {prompt}");
            _txtPrompt.Text = string.Empty;
            UpdateCharCount();

            ChatReply reply = await _chatService
                .AskAsync(prompt, _locationProvider.CurrentMapCode, CancellationToken.None)
                .ConfigureAwait(true);

            string tag = !reply.Success
                ? "NOTICE"
                : reply.MatchedDbRows > 0
                    ? $"SQLITE DB: {reply.MatchedDbRows.ToString(CultureInfo.InvariantCulture)} ROWS"
                    : "BL2 KNOWLEDGE";

            AppendMessage($"ECHO-AI [{tag}]: {reply.Text}");
            UpdateQuotaLabel(reply.RemainingSessionRequests);
        }
        catch (Exception ex)
        {
            AppendMessage($"ECHO-AI [ERROR]: {ex.Message}");
        }
        finally
        {
            SetWaitingState(false);
            _sending = false;
            _txtPrompt.Focus();
        }
    }

    private void AppendMessage(string message)
    {
        string prefix = string.IsNullOrEmpty(_txtTranscript.Text) ? string.Empty : Environment.NewLine + Environment.NewLine;
        _txtTranscript.Text += prefix + message;
        ScrollTranscriptToEnd();
    }

    private void ScrollTranscriptToEnd()
    {
        _txtTranscript.SelectionStart = _txtTranscript.Text.Length;
        _txtTranscript.SelectionLength = 0;
        _txtTranscript.ScrollToCaret();
    }
}

