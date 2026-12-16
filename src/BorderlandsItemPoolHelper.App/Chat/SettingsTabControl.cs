using System;
using System.Drawing;
using System.Windows.Forms;
using BorderlandsItemPoolHelper.App.Overlay;
using BorderlandsItemPoolHelper.App.Theme;
using DevExpress.Utils;
using DevExpress.XtraEditors;

namespace BorderlandsItemPoolHelper.App.Chat;

public sealed class SettingsTabControl : XtraUserControl
{
    private readonly GeminiApiKeyStore _keyStore;
    private readonly GeminiChatService _chatService;
    private readonly OverlaySettingsStore _overlaySettingsStore;

    private readonly TextEdit _txtToggleOverlayHotkey;
    private readonly SimpleButton _btnSetOverlayHotkey;
    private readonly SimpleButton _btnResetOverlayHotkey;
    private readonly TextEdit _txtToggleLockHotkey;
    private readonly SimpleButton _btnSetLockHotkey;
    private readonly SimpleButton _btnResetLockHotkey;
    private readonly TrackBarControl _trkOpacity;
    private readonly LabelControl _lblOpacityValue;
    private readonly LabelControl _lblOverlayStatus;

    private readonly ComboBoxEdit _cmbProvider;
    private readonly SpinEdit _spnTimeoutSeconds;
    private readonly TextEdit _txtGeminiKey;
    private readonly SimpleButton _btnSaveGemini;
    private readonly SimpleButton _btnClearGemini;
    private readonly LabelControl _lblGeminiStatus;

    private readonly TextEdit _txtGroqKey;
    private readonly SimpleButton _btnSaveGroq;
    private readonly SimpleButton _btnClearGroq;
    private readonly LabelControl _lblGroqStatus;

    private bool _suppressProviderChange;
    private bool _suppressOverlayChange;
    private HotkeyCaptureTarget _captureTarget;

    private enum HotkeyCaptureTarget
    {
        None = 0,
        ToggleOverlay = 1,
        ToggleLock = 2,
    }

    private sealed record ProviderOption(LlmProvider Provider, string Label)
    {
        public override string ToString() => Label;
    }

    public SettingsTabControl(
        GeminiApiKeyStore keyStore,
        GeminiChatService chatService,
        OverlaySettingsStore overlaySettingsStore)
    {
        _keyStore = keyStore ?? throw new ArgumentNullException(nameof(keyStore));
        _chatService = chatService ?? throw new ArgumentNullException(nameof(chatService));
        _overlaySettingsStore = overlaySettingsStore ?? throw new ArgumentNullException(nameof(overlaySettingsStore));

        SuspendLayout();
        BackColor = BorderlandsTheme.EchoDarker;
        ForeColor = BorderlandsTheme.TextPrimary;
        Dock = DockStyle.Fill;
        Name = nameof(SettingsTabControl);

        EchoPanelControl headerPanel = CreateHeaderPanel();
        EchoPanelControl overlayPanel = CreateOverlaySettingsPanel(
            out _txtToggleOverlayHotkey,
            out _btnSetOverlayHotkey,
            out _btnResetOverlayHotkey,
            out _txtToggleLockHotkey,
            out _btnSetLockHotkey,
            out _btnResetLockHotkey,
            out _trkOpacity,
            out _lblOpacityValue,
            out _lblOverlayStatus);
        EchoPanelControl providerPanel = CreateProviderPanel(out _cmbProvider, out _spnTimeoutSeconds);
        EchoPanelControl geminiPanel = CreateKeyPanel(
            "GOOGLE AI STUDIO API KEY (GEMINI 3.6 FLASH)",
            "PASTE YOUR GOOGLE AI STUDIO API KEY...",
            out _txtGeminiKey,
            out _btnSaveGemini,
            out _btnClearGemini,
            out _lblGeminiStatus);
        EchoPanelControl groqPanel = CreateKeyPanel(
            "GROQ API KEY (QWEN 3.8 27B // qwen/qwen3.8-27b)",
            "PASTE YOUR GROQ API KEY...",
            out _txtGroqKey,
            out _btnSaveGroq,
            out _btnClearGroq,
            out _lblGroqStatus);
        EchoPanelControl securityPanel = CreateSecurityPanel();

        _btnSetOverlayHotkey.Click += OnSetOverlayHotkeyClick;
        _btnResetOverlayHotkey.Click += OnResetOverlayHotkeyClick;
        _btnSetLockHotkey.Click += OnSetLockHotkeyClick;
        _btnResetLockHotkey.Click += OnResetLockHotkeyClick;
        _txtToggleOverlayHotkey.KeyDown += OnHotkeyTextKeyDown;
        _txtToggleLockHotkey.KeyDown += OnHotkeyTextKeyDown;
        _trkOpacity.EditValueChanged += OnOpacityChanged;

        _cmbProvider.SelectedIndexChanged += OnProviderChanged;
        _spnTimeoutSeconds.EditValueChanged += OnTimeoutChanged;
        _btnSaveGemini.Click += OnSaveGeminiClick;
        _btnClearGemini.Click += OnClearGeminiClick;
        _btnSaveGroq.Click += OnSaveGroqClick;
        _btnClearGroq.Click += OnClearGroqClick;

        var scrollHost = new XtraScrollableControl
        {
            Dock = DockStyle.Fill,
            AutoScroll = true,
            BackColor = BorderlandsTheme.EchoDarker,
            Padding = new Padding(0, 0, 6, 8),
        };

        // DockStyle.Top stacks bottom-to-top, so add in reverse visual order.
        scrollHost.Controls.Add(securityPanel);
        scrollHost.Controls.Add(CreateSpacer(10));
        scrollHost.Controls.Add(groqPanel);
        scrollHost.Controls.Add(CreateSpacer(10));
        scrollHost.Controls.Add(geminiPanel);
        scrollHost.Controls.Add(CreateSpacer(10));
        scrollHost.Controls.Add(providerPanel);
        scrollHost.Controls.Add(CreateSpacer(10));
        scrollHost.Controls.Add(overlayPanel);
        scrollHost.Controls.Add(CreateSpacer(10));
        scrollHost.Controls.Add(headerPanel);

        Controls.Add(scrollHost);

        ResumeLayout(performLayout: true);
        ReloadFromStore();
    }

    public void ReloadFromStore()
    {
        LoadOverlaySettingsIntoUi();
        LoadProviderSelection();
        LoadKeyIntoUi(LlmProvider.Gemini, _txtGeminiKey, _lblGeminiStatus);
        LoadKeyIntoUi(LlmProvider.Groq, _txtGroqKey, _lblGroqStatus);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _btnSetOverlayHotkey.Click -= OnSetOverlayHotkeyClick;
            _btnResetOverlayHotkey.Click -= OnResetOverlayHotkeyClick;
            _btnSetLockHotkey.Click -= OnSetLockHotkeyClick;
            _btnResetLockHotkey.Click -= OnResetLockHotkeyClick;
            _txtToggleOverlayHotkey.KeyDown -= OnHotkeyTextKeyDown;
            _txtToggleLockHotkey.KeyDown -= OnHotkeyTextKeyDown;
            _trkOpacity.EditValueChanged -= OnOpacityChanged;

            _cmbProvider.SelectedIndexChanged -= OnProviderChanged;
            _spnTimeoutSeconds.EditValueChanged -= OnTimeoutChanged;
            _btnSaveGemini.Click -= OnSaveGeminiClick;
            _btnClearGemini.Click -= OnClearGeminiClick;
            _btnSaveGroq.Click -= OnSaveGroqClick;
            _btnClearGroq.Click -= OnClearGroqClick;
        }

        base.Dispose(disposing);
    }

    private static EchoPanelControl CreateHeaderPanel()
    {
        var panel = new EchoPanelControl
        {
            Dock = DockStyle.Top,
            Height = 52,
            GradientTop = BorderlandsTheme.EchoCyan,
            GradientBottom = BorderlandsTheme.EchoTeal,
            ChamferSize = 10,
            Padding = new Padding(14, 10, 14, 10),
        };

        var title = new LabelControl
        {
            Text = "ECHO-NET // OVERLAY & AI SERVICE SETTINGS",
            Dock = DockStyle.Fill,
            AutoSizeMode = LabelAutoSizeMode.None,
        };
        title.Appearance.Font = BorderlandsTheme.CreateDisplayFont(13F, FontStyle.Bold);
        title.Appearance.ForeColor = BorderlandsTheme.TextPrimary;
        title.Appearance.TextOptions.VAlignment = VertAlignment.Center;
        title.Appearance.Options.UseFont = true;
        title.Appearance.Options.UseForeColor = true;
        title.Appearance.Options.UseTextOptions = true;

        panel.Controls.Add(title);
        return panel;
    }

    private static EchoPanelControl CreateOverlaySettingsPanel(
        out TextEdit txtToggleOverlay,
        out SimpleButton btnSetOverlay,
        out SimpleButton btnResetOverlay,
        out TextEdit txtToggleLock,
        out SimpleButton btnSetLock,
        out SimpleButton btnResetLock,
        out TrackBarControl trkOpacity,
        out LabelControl lblOpacityValue,
        out LabelControl lblOverlayStatus)
    {
        var panel = new EchoPanelControl
        {
            Dock = DockStyle.Top,
            Height = 202,
            GradientTop = BorderlandsTheme.EchoTeal,
            GradientBottom = BorderlandsTheme.EchoDeep,
            ChamferSize = 10,
            ShowScanlines = false,
            Padding = new Padding(14, 10, 14, 10),
        };

        LabelControl heading = CreateSectionLabel("OVERLAY HOTKEYS & OPACITY");

        Panel overlayHotkeyRow = CreateHotkeyRow(
            "TOGGLE OVERLAY:",
            out txtToggleOverlay,
            out btnSetOverlay,
            out btnResetOverlay);

        Panel lockHotkeyRow = CreateHotkeyRow(
            "LOCK / UNLOCK OVERLAY:",
            out txtToggleLock,
            out btnSetLock,
            out btnResetLock);

        var opacityRow = new Panel
        {
            Dock = DockStyle.Top,
            Height = 36,
            BackColor = Color.Transparent,
        };

        var lblOpacityCaption = new LabelControl
        {
            Text = "OVERLAY OPACITY:",
            Dock = DockStyle.Left,
            Width = 178,
            AutoSizeMode = LabelAutoSizeMode.None,
        };
        lblOpacityCaption.Appearance.Font = BorderlandsTheme.CreateBodyFont(9F, FontStyle.Bold);
        lblOpacityCaption.Appearance.ForeColor = BorderlandsTheme.TextPrimary;
        lblOpacityCaption.Appearance.TextOptions.VAlignment = VertAlignment.Center;
        lblOpacityCaption.Appearance.Options.UseFont = true;
        lblOpacityCaption.Appearance.Options.UseForeColor = true;
        lblOpacityCaption.Appearance.Options.UseTextOptions = true;

        lblOpacityValue = new LabelControl
        {
            Text = "90%",
            Dock = DockStyle.Right,
            Width = 56,
            AutoSizeMode = LabelAutoSizeMode.None,
        };
        lblOpacityValue.Appearance.Font = BorderlandsTheme.CreateDisplayFont(11F, FontStyle.Bold);
        lblOpacityValue.Appearance.ForeColor = BorderlandsTheme.AccentYellow;
        lblOpacityValue.Appearance.TextOptions.HAlignment = HorzAlignment.Far;
        lblOpacityValue.Appearance.TextOptions.VAlignment = VertAlignment.Center;
        lblOpacityValue.Appearance.Options.UseFont = true;
        lblOpacityValue.Appearance.Options.UseForeColor = true;
        lblOpacityValue.Appearance.Options.UseTextOptions = true;

        trkOpacity = new TrackBarControl
        {
            Dock = DockStyle.Fill,
            BackColor = Color.Transparent,
        };
        trkOpacity.Properties.Minimum = (int)Math.Round(OverlaySettings.MinOpacity * 100);
        trkOpacity.Properties.Maximum = (int)Math.Round(OverlaySettings.MaxOpacity * 100);
        trkOpacity.Properties.TickFrequency = 10;
        trkOpacity.Properties.SmallChange = 5;
        trkOpacity.Properties.LargeChange = 10;
        trkOpacity.Properties.ShowLabels = false;
        trkOpacity.Properties.Appearance.BackColor = Color.Transparent;
        trkOpacity.Properties.Appearance.Options.UseBackColor = true;

        opacityRow.Controls.Add(trkOpacity);
        opacityRow.Controls.Add(lblOpacityCaption);
        opacityRow.Controls.Add(lblOpacityValue);

        lblOverlayStatus = new LabelControl
        {
            Dock = DockStyle.Top,
            Height = 22,
            AutoSizeMode = LabelAutoSizeMode.None,
            Text = "Click SET then press any key combo (Esc to cancel).",
        };
        lblOverlayStatus.Appearance.Font = BorderlandsTheme.CreateBodyFont(8.5F, FontStyle.Bold);
        lblOverlayStatus.Appearance.ForeColor = BorderlandsTheme.TextMuted;
        lblOverlayStatus.Appearance.TextOptions.VAlignment = VertAlignment.Center;
        lblOverlayStatus.Appearance.Options.UseFont = true;
        lblOverlayStatus.Appearance.Options.UseForeColor = true;
        lblOverlayStatus.Appearance.Options.UseTextOptions = true;

        // DockStyle.Top stacks bottom-to-top.
        panel.Controls.Add(lblOverlayStatus);
        panel.Controls.Add(CreateSpacer(4));
        panel.Controls.Add(opacityRow);
        panel.Controls.Add(CreateSpacer(6));
        panel.Controls.Add(lockHotkeyRow);
        panel.Controls.Add(CreateSpacer(6));
        panel.Controls.Add(overlayHotkeyRow);
        panel.Controls.Add(CreateSpacer(6));
        panel.Controls.Add(heading);
        return panel;
    }

    private static Panel CreateHotkeyRow(
        string caption,
        out TextEdit textBox,
        out SimpleButton setButton,
        out SimpleButton resetButton)
    {
        var row = new Panel
        {
            Dock = DockStyle.Top,
            Height = 32,
            BackColor = Color.Transparent,
        };

        var label = new LabelControl
        {
            Text = caption,
            Dock = DockStyle.Left,
            Width = 178,
            AutoSizeMode = LabelAutoSizeMode.None,
        };
        label.Appearance.Font = BorderlandsTheme.CreateBodyFont(9F, FontStyle.Bold);
        label.Appearance.ForeColor = BorderlandsTheme.TextPrimary;
        label.Appearance.TextOptions.VAlignment = VertAlignment.Center;
        label.Appearance.Options.UseFont = true;
        label.Appearance.Options.UseForeColor = true;
        label.Appearance.Options.UseTextOptions = true;

        textBox = new TextEdit
        {
            Dock = DockStyle.Fill,
        };
        BorderlandsTheme.ApplyTextEditStyle(textBox, "PRESS KEYS...");
        textBox.Properties.ReadOnly = true;

        setButton = new SimpleButton
        {
            Text = "SET",
            Dock = DockStyle.Right,
            Width = 84,
        };
        BorderlandsTheme.ApplyButtonStyle(setButton, highlighted: true);

        resetButton = new SimpleButton
        {
            Text = "RESET",
            Dock = DockStyle.Right,
            Width = 82,
        };
        BorderlandsTheme.ApplyButtonStyle(resetButton, highlighted: false);

        Panel gap1 = new() { Dock = DockStyle.Right, Width = 8, BackColor = Color.Transparent };
        Panel gap2 = new() { Dock = DockStyle.Right, Width = 8, BackColor = Color.Transparent };

        row.Controls.Add(textBox);
        row.Controls.Add(label);
        row.Controls.Add(gap1);
        row.Controls.Add(setButton);
        row.Controls.Add(gap2);
        row.Controls.Add(resetButton);
        return row;
    }

    private static EchoPanelControl CreateProviderPanel(out ComboBoxEdit combo, out SpinEdit timeoutSpin)
    {
        var panel = new EchoPanelControl
        {
            Dock = DockStyle.Top,
            Height = 126,
            GradientTop = BorderlandsTheme.EchoTeal,
            GradientBottom = BorderlandsTheme.EchoDeep,
            ChamferSize = 10,
            ShowScanlines = false,
            Padding = new Padding(14, 10, 14, 10),
        };

        var label = CreateSectionLabel("ACTIVE AI SERVICE & TIMEOUT");

        combo = new ComboBoxEdit
        {
            Dock = DockStyle.Top,
            Height = 30,
        };
        BorderlandsTheme.ApplyComboBoxStyle(combo);
        combo.Properties.Items.Add(new ProviderOption(LlmProvider.Gemini, "Google AI Studio — Gemini 3.6 Flash (gemini-3.6-flash)"));
        combo.Properties.Items.Add(new ProviderOption(LlmProvider.Groq, "Groq — Qwen 3.8 27B (qwen/qwen3.8-27b)"));

        var timeoutRow = new Panel
        {
            Dock = DockStyle.Top,
            Height = 30,
            BackColor = Color.Transparent,
        };

        var lblTimeout = new LabelControl
        {
            Text = "REQUEST TIMEOUT (SEC):",
            Dock = DockStyle.Left,
            Width = 178,
            AutoSizeMode = LabelAutoSizeMode.None,
        };
        lblTimeout.Appearance.Font = BorderlandsTheme.CreateBodyFont(9F, FontStyle.Bold);
        lblTimeout.Appearance.ForeColor = BorderlandsTheme.TextPrimary;
        lblTimeout.Appearance.TextOptions.VAlignment = VertAlignment.Center;
        lblTimeout.Appearance.Options.UseFont = true;
        lblTimeout.Appearance.Options.UseForeColor = true;
        lblTimeout.Appearance.Options.UseTextOptions = true;

        timeoutSpin = new SpinEdit
        {
            Dock = DockStyle.Left,
            Width = 100,
        };
        BorderlandsTheme.ApplyTextEditStyle(timeoutSpin, "300");
        timeoutSpin.Properties.MinValue = GeminiApiKeyStore.MinTimeoutSeconds;
        timeoutSpin.Properties.MaxValue = GeminiApiKeyStore.MaxTimeoutSeconds;
        timeoutSpin.Properties.Increment = 15;
        timeoutSpin.Properties.IsFloatValue = false;

        var lblHint = new LabelControl
        {
            Text = "   Range: 10s – 600s (default: 300s)",
            Dock = DockStyle.Fill,
            AutoSizeMode = LabelAutoSizeMode.None,
        };
        lblHint.Appearance.Font = BorderlandsTheme.CreateBodyFont(8.5F, FontStyle.Italic);
        lblHint.Appearance.ForeColor = BorderlandsTheme.TextMuted;
        lblHint.Appearance.TextOptions.VAlignment = VertAlignment.Center;
        lblHint.Appearance.Options.UseFont = true;
        lblHint.Appearance.Options.UseForeColor = true;
        lblHint.Appearance.Options.UseTextOptions = true;

        timeoutRow.Controls.Add(lblHint);
        timeoutRow.Controls.Add(timeoutSpin);
        timeoutRow.Controls.Add(lblTimeout);

        panel.Controls.Add(timeoutRow);
        panel.Controls.Add(CreateSpacer(8));
        panel.Controls.Add(combo);
        panel.Controls.Add(CreateSpacer(4));
        panel.Controls.Add(label);
        return panel;
    }

    private static EchoPanelControl CreateKeyPanel(
        string heading,
        string placeholder,
        out TextEdit textBox,
        out SimpleButton saveButton,
        out SimpleButton clearButton,
        out LabelControl statusLabel)
    {
        var panel = new EchoPanelControl
        {
            Dock = DockStyle.Top,
            Height = 114,
            GradientTop = BorderlandsTheme.EchoTeal,
            GradientBottom = BorderlandsTheme.EchoDeep,
            ChamferSize = 10,
            ShowScanlines = false,
            Padding = new Padding(14, 10, 14, 10),
        };

        LabelControl label = CreateSectionLabel(heading);

        var row = new Panel
        {
            Dock = DockStyle.Top,
            Height = 32,
            BackColor = Color.Transparent,
        };

        textBox = new TextEdit
        {
            Dock = DockStyle.Fill,
        };
        BorderlandsTheme.ApplyTextEditStyle(textBox, placeholder);
        textBox.Properties.UseSystemPasswordChar = false;
        textBox.Properties.PasswordChar = '\0';

        saveButton = new SimpleButton
        {
            Text = "SAVE KEY",
            Dock = DockStyle.Right,
            Width = 102,
        };
        BorderlandsTheme.ApplyButtonStyle(saveButton, highlighted: true);

        clearButton = new SimpleButton
        {
            Text = "CLEAR",
            Dock = DockStyle.Right,
            Width = 82,
        };
        BorderlandsTheme.ApplyButtonStyle(clearButton, highlighted: false);

        Panel gap1 = new() { Dock = DockStyle.Right, Width = 8, BackColor = Color.Transparent };
        Panel gap2 = new() { Dock = DockStyle.Right, Width = 8, BackColor = Color.Transparent };

        row.Controls.Add(textBox);
        row.Controls.Add(gap1);
        row.Controls.Add(saveButton);
        row.Controls.Add(gap2);
        row.Controls.Add(clearButton);

        statusLabel = new LabelControl
        {
            Dock = DockStyle.Top,
            Height = 22,
            AutoSizeMode = LabelAutoSizeMode.None,
            Text = "Not configured",
        };
        statusLabel.Appearance.Font = BorderlandsTheme.CreateBodyFont(8.5F, FontStyle.Bold);
        statusLabel.Appearance.ForeColor = BorderlandsTheme.TextMuted;
        statusLabel.Appearance.TextOptions.VAlignment = VertAlignment.Center;
        statusLabel.Appearance.Options.UseFont = true;
        statusLabel.Appearance.Options.UseForeColor = true;
        statusLabel.Appearance.Options.UseTextOptions = true;

        panel.Controls.Add(statusLabel);
        panel.Controls.Add(CreateSpacer(6));
        panel.Controls.Add(row);
        panel.Controls.Add(CreateSpacer(4));
        panel.Controls.Add(label);
        return panel;
    }

    private static EchoPanelControl CreateSecurityPanel()
    {
        var panel = new EchoPanelControl
        {
            Dock = DockStyle.Top,
            Height = 132,
            GradientTop = BorderlandsTheme.EchoDeep,
            GradientBottom = BorderlandsTheme.EchoDarker,
            ChamferSize = 10,
            ShowScanlines = false,
            Padding = new Padding(14, 10, 14, 10),
        };

        LabelControl title = CreateSectionLabel("SECURITY & TOKEN GUARDRAILS");

        var body = new LabelControl
        {
            Dock = DockStyle.Fill,
            AutoSizeMode = LabelAutoSizeMode.None,
            Text =
                "• Saved keys are encrypted with Windows DPAPI (CurrentUser scope) and never bundled into builds.\r\n" +
                "• Keys placed in gemini.apikey.txt or groq.apikey.txt are automatically loaded in plain text above and sealed to DPAPI.\r\n" +
                "• Both Gemini and Groq share the same Borderlands 2 system prompt, SQLite loot DB grounding, and token safeguards:\r\n" +
                "  600-char max prompt | 3s cooldown | 10 req/min | 60 req/session | 512 max output tokens | injection filter.",
        };
        body.Appearance.Font = BorderlandsTheme.CreateBodyFont(9F);
        body.Appearance.ForeColor = BorderlandsTheme.TextPrimary;
        body.Appearance.TextOptions.WordWrap = WordWrap.Wrap;
        body.Appearance.Options.UseFont = true;
        body.Appearance.Options.UseForeColor = true;
        body.Appearance.Options.UseTextOptions = true;

        panel.Controls.Add(body);
        panel.Controls.Add(CreateSpacer(4));
        panel.Controls.Add(title);
        return panel;
    }

    private static LabelControl CreateSectionLabel(string text)
    {
        var label = new LabelControl
        {
            Text = text,
            Dock = DockStyle.Top,
            Height = 20,
            AutoSizeMode = LabelAutoSizeMode.None,
        };
        label.Appearance.Font = BorderlandsTheme.CreateDisplayFont(10.5F, FontStyle.Bold);
        label.Appearance.ForeColor = BorderlandsTheme.AccentYellow;
        label.Appearance.Options.UseFont = true;
        label.Appearance.Options.UseForeColor = true;
        return label;
    }

    private static Panel CreateSpacer(int height) =>
        new() { Dock = DockStyle.Top, Height = height, BackColor = Color.Transparent };

    private void LoadProviderSelection()
    {
        _suppressProviderChange = true;
        try
        {
            _spnTimeoutSeconds.Value = GeminiApiKeyStore.ClampTimeoutSeconds(_chatService.RequestTimeoutSeconds);

            LlmProvider current = _chatService.ActiveProvider;
            for (int i = 0; i < _cmbProvider.Properties.Items.Count; i++)
            {
                if (_cmbProvider.Properties.Items[i] is ProviderOption opt && opt.Provider == current)
                {
                    _cmbProvider.SelectedIndex = i;
                    return;
                }
            }

            if (_cmbProvider.Properties.Items.Count > 0)
            {
                _cmbProvider.SelectedIndex = 0;
            }
        }
        finally
        {
            _suppressProviderChange = false;
        }
    }

    private void LoadKeyIntoUi(LlmProvider provider, TextEdit target, LabelControl statusLabel)
    {
        ApiKeyLookupResult result = _keyStore.GetApiKeyWithSource(provider);
        target.Text = result.Key ?? string.Empty;

        string fileName = provider == LlmProvider.Groq ? GeminiApiKeyStore.GroqKeyFileName : GeminiApiKeyStore.KeyFileName;
        string envName = provider == LlmProvider.Groq ? GeminiApiKeyStore.GroqEnvVarName : GeminiApiKeyStore.EnvVarName;

        statusLabel.Text = result.Source switch
        {
            ApiKeySource.TextFile => $"Loaded from {fileName} (also sealed to Windows DPAPI)",
            ApiKeySource.DpapiProtected => "Loaded from Windows DPAPI",
            ApiKeySource.EnvironmentVariable => $"Loaded from {envName} environment variable",
            _ => "Not configured",
        };
    }

    private void OnProviderChanged(object? sender, EventArgs e)
    {
        if (_suppressProviderChange || _cmbProvider.SelectedItem is not ProviderOption option)
        {
            return;
        }

        _chatService.SetActiveProvider(option.Provider);
    }

    private void OnTimeoutChanged(object? sender, EventArgs e)
    {
        if (_suppressProviderChange)
        {
            return;
        }

        int seconds = (int)Math.Round(_spnTimeoutSeconds.Value);
        _chatService.SetRequestTimeoutSeconds(seconds);
    }

    private void OnSaveGeminiClick(object? sender, EventArgs e) =>
        SaveKey(LlmProvider.Gemini, _txtGeminiKey.Text, _lblGeminiStatus);

    private void OnClearGeminiClick(object? sender, EventArgs e) =>
        ClearKey(LlmProvider.Gemini, _txtGeminiKey, _lblGeminiStatus);

    private void OnSaveGroqClick(object? sender, EventArgs e) =>
        SaveKey(LlmProvider.Groq, _txtGroqKey.Text, _lblGroqStatus);

    private void OnClearGroqClick(object? sender, EventArgs e) =>
        ClearKey(LlmProvider.Groq, _txtGroqKey, _lblGroqStatus);

    private void SaveKey(LlmProvider provider, string? rawText, LabelControl statusLabel)
    {
        string? parsed = GeminiApiKeyStore.ParseKeyFromText(rawText);
        if (string.IsNullOrWhiteSpace(parsed))
        {
            statusLabel.Text = "Invalid or empty key (must be at least 10 characters).";
            return;
        }

        _keyStore.SaveProtectedKey(provider, parsed);
        statusLabel.Text = "Saved & sealed with Windows DPAPI.";
    }

    private void LoadOverlaySettingsIntoUi()
    {
        _suppressOverlayChange = true;
        try
        {
            OverlaySettings current = _overlaySettingsStore.Current;
            _captureTarget = HotkeyCaptureTarget.None;
            _txtToggleOverlayHotkey.Text = current.ToggleOverlayHotkey.FormatDisplay();
            _txtToggleLockHotkey.Text = current.ToggleLockHotkey.FormatDisplay();
            int pct = Math.Clamp((int)Math.Round(current.Opacity * 100.0), 20, 100);
            _trkOpacity.Value = pct;
            _lblOpacityValue.Text = $"{pct}%";
            BorderlandsTheme.ApplyButtonStyle(_btnSetOverlayHotkey, highlighted: true);
            BorderlandsTheme.ApplyButtonStyle(_btnSetLockHotkey, highlighted: true);
        }
        finally
        {
            _suppressOverlayChange = false;
        }
    }

    private void BeginHotkeyCapture(HotkeyCaptureTarget target)
    {
        _captureTarget = target;
        OverlaySettings current = _overlaySettingsStore.Current;
        if (target == HotkeyCaptureTarget.ToggleOverlay)
        {
            _txtToggleOverlayHotkey.Text = "PRESS KEYS (ESC TO CANCEL)...";
            _txtToggleLockHotkey.Text = current.ToggleLockHotkey.FormatDisplay();
            _txtToggleOverlayHotkey.Focus();
            _lblOverlayStatus.Text = "Listening for new Toggle Overlay hotkey (press Esc to cancel)...";
        }
        else
        {
            _txtToggleLockHotkey.Text = "PRESS KEYS (ESC TO CANCEL)...";
            _txtToggleOverlayHotkey.Text = current.ToggleOverlayHotkey.FormatDisplay();
            _txtToggleLockHotkey.Focus();
            _lblOverlayStatus.Text = "Listening for new Lock/Unlock Overlay hotkey (press Esc to cancel)...";
        }
    }

    private void OnSetOverlayHotkeyClick(object? sender, EventArgs e) =>
        BeginHotkeyCapture(HotkeyCaptureTarget.ToggleOverlay);

    private void OnSetLockHotkeyClick(object? sender, EventArgs e) =>
        BeginHotkeyCapture(HotkeyCaptureTarget.ToggleLock);

    private void OnResetOverlayHotkeyClick(object? sender, EventArgs e) =>
        ApplyHotkeyChange(HotkeyCaptureTarget.ToggleOverlay, HotkeyBinding.DefaultToggleOverlay);

    private void OnResetLockHotkeyClick(object? sender, EventArgs e) =>
        ApplyHotkeyChange(HotkeyCaptureTarget.ToggleLock, HotkeyBinding.DefaultToggleLock);

    private void OnHotkeyTextKeyDown(object? sender, KeyEventArgs e)
    {
        if (_captureTarget == HotkeyCaptureTarget.None)
        {
            return;
        }

        e.SuppressKeyPress = true;
        e.Handled = true;

        if (e.KeyCode == Keys.Escape)
        {
            _captureTarget = HotkeyCaptureTarget.None;
            LoadOverlaySettingsIntoUi();
            _lblOverlayStatus.Text = "Hotkey change canceled.";
            return;
        }

        if (HotkeyBinding.IsModifierOnlyKey(e.KeyCode))
        {
            return;
        }

        HotkeyCaptureTarget target = _captureTarget;
        _captureTarget = HotkeyCaptureTarget.None;
        ApplyHotkeyChange(target, new HotkeyBinding(e.Modifiers, e.KeyCode));
    }

    private void ApplyHotkeyChange(HotkeyCaptureTarget target, HotkeyBinding candidate)
    {
        OverlaySettings current = _overlaySettingsStore.Current;
        OverlaySettings updated = target == HotkeyCaptureTarget.ToggleOverlay
            ? current with { ToggleOverlayHotkey = candidate }
            : current with { ToggleLockHotkey = candidate };

        if (updated.ToggleOverlayHotkey == updated.ToggleLockHotkey)
        {
            LoadOverlaySettingsIntoUi();
            _lblOverlayStatus.Text = "Cannot assign the same hotkey to both Toggle Overlay and Lock Overlay.";
            return;
        }

        _overlaySettingsStore.Save(updated);
        LoadOverlaySettingsIntoUi();
        _lblOverlayStatus.Text =
            $"Saved: Overlay={updated.ToggleOverlayHotkey.FormatDisplay()}, Lock={updated.ToggleLockHotkey.FormatDisplay()}, Opacity={(int)Math.Round(updated.Opacity * 100)}%.";
    }

    private void OnOpacityChanged(object? sender, EventArgs e)
    {
        if (_suppressOverlayChange)
        {
            return;
        }

        int pct = Math.Clamp(_trkOpacity.Value, 20, 100);
        _lblOpacityValue.Text = $"{pct}%";

        OverlaySettings updated = _overlaySettingsStore.Current with { Opacity = pct / 100.0 };
        _overlaySettingsStore.Save(updated);
        _lblOverlayStatus.Text = $"Overlay opacity set to {pct}%.";
    }

    private void ClearKey(LlmProvider provider, TextEdit textBox, LabelControl statusLabel)
    {
        _keyStore.DeleteProtectedKey(provider);
        textBox.Text = string.Empty;
        statusLabel.Text = "Cleared DPAPI key (if a .txt file or env var exists, remove it too).";
    }
}

