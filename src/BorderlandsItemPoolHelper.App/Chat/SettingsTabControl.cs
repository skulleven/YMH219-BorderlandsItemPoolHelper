using System;
using System.Drawing;
using System.Windows.Forms;
using BorderlandsItemPoolHelper.App.Theme;
using DevExpress.Utils;
using DevExpress.XtraEditors;

namespace BorderlandsItemPoolHelper.App.Chat;

public sealed class SettingsTabControl : XtraUserControl
{
    private readonly GeminiApiKeyStore _keyStore;
    private readonly GeminiChatService _chatService;

    private readonly ComboBoxEdit _cmbProvider;
    private readonly TextEdit _txtGeminiKey;
    private readonly SimpleButton _btnSaveGemini;
    private readonly SimpleButton _btnClearGemini;
    private readonly LabelControl _lblGeminiStatus;

    private readonly TextEdit _txtGroqKey;
    private readonly SimpleButton _btnSaveGroq;
    private readonly SimpleButton _btnClearGroq;
    private readonly LabelControl _lblGroqStatus;

    private bool _suppressProviderChange;

    private sealed record ProviderOption(LlmProvider Provider, string Label)
    {
        public override string ToString() => Label;
    }

    public SettingsTabControl(GeminiApiKeyStore keyStore, GeminiChatService chatService)
    {
        _keyStore = keyStore ?? throw new ArgumentNullException(nameof(keyStore));
        _chatService = chatService ?? throw new ArgumentNullException(nameof(chatService));

        SuspendLayout();
        BackColor = BorderlandsTheme.EchoDarker;
        ForeColor = BorderlandsTheme.TextPrimary;
        Dock = DockStyle.Fill;
        Name = nameof(SettingsTabControl);

        EchoPanelControl headerPanel = CreateHeaderPanel();
        EchoPanelControl providerPanel = CreateProviderPanel(out _cmbProvider);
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

        _cmbProvider.SelectedIndexChanged += OnProviderChanged;
        _btnSaveGemini.Click += OnSaveGeminiClick;
        _btnClearGemini.Click += OnClearGeminiClick;
        _btnSaveGroq.Click += OnSaveGroqClick;
        _btnClearGroq.Click += OnClearGroqClick;

        // DockStyle.Top stacks bottom-to-top, so add in reverse visual order.
        Controls.Add(securityPanel);
        Controls.Add(CreateSpacer(10));
        Controls.Add(groqPanel);
        Controls.Add(CreateSpacer(10));
        Controls.Add(geminiPanel);
        Controls.Add(CreateSpacer(10));
        Controls.Add(providerPanel);
        Controls.Add(CreateSpacer(10));
        Controls.Add(headerPanel);

        ResumeLayout(performLayout: true);
        ReloadFromStore();
    }

    public void ReloadFromStore()
    {
        LoadProviderSelection();
        LoadKeyIntoUi(LlmProvider.Gemini, _txtGeminiKey, _lblGeminiStatus);
        LoadKeyIntoUi(LlmProvider.Groq, _txtGroqKey, _lblGroqStatus);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _cmbProvider.SelectedIndexChanged -= OnProviderChanged;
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
            Text = "ECHO-NET // AI SERVICE & API KEY SETTINGS",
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

    private static EchoPanelControl CreateProviderPanel(out ComboBoxEdit combo)
    {
        var panel = new EchoPanelControl
        {
            Dock = DockStyle.Top,
            Height = 84,
            GradientTop = BorderlandsTheme.EchoTeal,
            GradientBottom = BorderlandsTheme.EchoDeep,
            ChamferSize = 10,
            ShowScanlines = false,
            Padding = new Padding(14, 10, 14, 10),
        };

        var label = CreateSectionLabel("ACTIVE AI SERVICE");

        combo = new ComboBoxEdit
        {
            Dock = DockStyle.Top,
            Height = 30,
        };
        BorderlandsTheme.ApplyComboBoxStyle(combo);
        combo.Properties.Items.Add(new ProviderOption(LlmProvider.Gemini, "Google AI Studio — Gemini 3.6 Flash (gemini-3.6-flash)"));
        combo.Properties.Items.Add(new ProviderOption(LlmProvider.Groq, "Groq — Qwen 3.8 27B (qwen/qwen3.8-27b)"));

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
            Dock = DockStyle.Fill,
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

    private void ClearKey(LlmProvider provider, TextEdit textBox, LabelControl statusLabel)
    {
        _keyStore.DeleteProtectedKey(provider);
        textBox.Text = string.Empty;
        statusLabel.Text = "Cleared DPAPI key (if a .txt file or env var exists, remove it too).";
    }
}

