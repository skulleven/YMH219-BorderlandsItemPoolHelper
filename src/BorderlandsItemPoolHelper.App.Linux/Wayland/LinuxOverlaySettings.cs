using System;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Avalonia.Input;

namespace BorderlandsItemPoolHelper.App.Linux.Wayland;

public readonly record struct LinuxHotkeyBinding(KeyModifiers Modifiers, Key Key)
{
    private const KeyModifiers RelevantMask =
        KeyModifiers.Control | KeyModifiers.Alt | KeyModifiers.Shift | KeyModifiers.Meta;

    public static LinuxHotkeyBinding DefaultToggleOverlay =>
        new(KeyModifiers.Control | KeyModifiers.Shift, Key.O);

    public static LinuxHotkeyBinding DefaultToggleLock =>
        new(KeyModifiers.Control | KeyModifiers.Shift, Key.L);

    public static bool IsModifierOnlyKey(Key key) => key switch
    {
        Key.None
        or Key.LeftCtrl
        or Key.RightCtrl
        or Key.LeftShift
        or Key.RightShift
        or Key.LeftAlt
        or Key.RightAlt
        or Key.LWin
        or Key.RWin => true,
        _ => false,
    };

    public bool IsValid => !IsModifierOnlyKey(Key);

    public bool Matches(KeyModifiers modifiers, Key key) =>
        Key == key && (Modifiers & RelevantMask) == (modifiers & RelevantMask);

    public string FormatDisplay()
    {
        var builder = new StringBuilder(32);

        if ((Modifiers & KeyModifiers.Control) != 0)
        {
            builder.Append("Ctrl+");
        }

        if ((Modifiers & KeyModifiers.Alt) != 0)
        {
            builder.Append("Alt+");
        }

        if ((Modifiers & KeyModifiers.Shift) != 0)
        {
            builder.Append("Shift+");
        }

        if ((Modifiers & KeyModifiers.Meta) != 0)
        {
            builder.Append("Meta+");
        }

        builder.Append(FormatKey(Key));
        return builder.ToString();
    }

    public static bool TryParse(string? text, out LinuxHotkeyBinding binding)
    {
        binding = default;
        if (string.IsNullOrWhiteSpace(text))
        {
            return false;
        }

        string[] parts = text.Split('+');
        KeyModifiers modifiers = KeyModifiers.None;
        Key? primaryKey = null;

        foreach (string rawPart in parts)
        {
            string part = rawPart.Trim();
            if (part.Length == 0)
            {
                return false;
            }

            if (TryParseModifier(part, out KeyModifiers modifier))
            {
                if ((modifiers & modifier) != 0)
                {
                    return false;
                }

                modifiers |= modifier;
                continue;
            }

            if (primaryKey is not null || !TryParseKey(part, out Key parsedKey))
            {
                return false;
            }

            primaryKey = parsedKey;
        }

        if (primaryKey is null || IsModifierOnlyKey(primaryKey.Value))
        {
            return false;
        }

        binding = new LinuxHotkeyBinding(modifiers, primaryKey.Value);
        return true;
    }

    public override string ToString() => FormatDisplay();

    private static string FormatKey(Key key)
    {
        if (key is >= Key.D0 and <= Key.D9)
        {
            return ((int)(key - Key.D0)).ToString(CultureInfo.InvariantCulture);
        }

        return key switch
        {
            Key.Return => "Enter",
            Key.Escape => "Esc",
            Key.Space => "Space",
            Key.Tab => "Tab",
            _ => key.ToString(),
        };
    }

    private static bool TryParseModifier(string token, out KeyModifiers modifier)
    {
        modifier = KeyModifiers.None;
        switch (token.ToUpperInvariant())
        {
            case "CTRL":
            case "CONTROL":
                modifier = KeyModifiers.Control;
                return true;
            case "ALT":
                modifier = KeyModifiers.Alt;
                return true;
            case "SHIFT":
                modifier = KeyModifiers.Shift;
                return true;
            case "META":
            case "SUPER":
            case "WIN":
                modifier = KeyModifiers.Meta;
                return true;
            default:
                return false;
        }
    }

    private static bool TryParseKey(string token, out Key key)
    {
        key = Key.None;
        string upper = token.ToUpperInvariant();

        if (upper.Length == 1)
        {
            char ch = upper[0];
            if (ch is >= 'A' and <= 'Z')
            {
                key = Key.A + (ch - 'A');
                return true;
            }

            if (ch is >= '0' and <= '9')
            {
                key = Key.D0 + (ch - '0');
                return true;
            }

            return false;
        }

        if (upper.Length >= 2 && upper[0] == 'F'
            && int.TryParse(upper.AsSpan(1), NumberStyles.None, CultureInfo.InvariantCulture, out int fnNumber)
            && fnNumber is >= 1 and <= 24)
        {
            key = Key.F1 + (fnNumber - 1);
            return true;
        }

        switch (upper)
        {
            case "SPACE":
                key = Key.Space;
                return true;
            case "TAB":
                key = Key.Tab;
                return true;
            case "ENTER":
            case "RETURN":
                key = Key.Return;
                return true;
            case "ESC":
            case "ESCAPE":
                key = Key.Escape;
                return true;
        }

        if (int.TryParse(token, NumberStyles.Integer, CultureInfo.InvariantCulture, out _))
        {
            return false;
        }

        if (!Enum.TryParse<Key>(token, ignoreCase: true, out Key parsed) || IsModifierOnlyKey(parsed))
        {
            return false;
        }

        key = parsed;
        return true;
    }
}

public sealed record LinuxOverlaySettings
{
    public const double DefaultOpacity = 0.90;
    public const double MinOpacity = 0.20;
    public const double MaxOpacity = 1.00;

    public LinuxHotkeyBinding ToggleOverlayHotkey { get; init; } = LinuxHotkeyBinding.DefaultToggleOverlay;

    public LinuxHotkeyBinding ToggleLockHotkey { get; init; } = LinuxHotkeyBinding.DefaultToggleLock;

    public double Opacity { get; init; } = DefaultOpacity;

    public static LinuxOverlaySettings Default => new();

    public static double ClampOpacity(double opacity) =>
        double.IsNaN(opacity) || double.IsInfinity(opacity)
            ? DefaultOpacity
            : Math.Clamp(opacity, MinOpacity, MaxOpacity);
}

public sealed class LinuxOverlaySettingsStore
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.Never,
    };

    private readonly string _filePath;

    public LinuxOverlaySettingsStore(string? filePath = null)
    {
        _filePath = string.IsNullOrWhiteSpace(filePath)
            ? Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "BorderlandsItemPoolHelper",
                "overlay.settings.json")
            : filePath;

        Current = Load();
    }

    public LinuxOverlaySettings Current { get; private set; }

    public event EventHandler<LinuxOverlaySettings>? SettingsChanged;

    public LinuxOverlaySettings Load()
    {
        try
        {
            if (!File.Exists(_filePath))
            {
                return LinuxOverlaySettings.Default;
            }

            string json = File.ReadAllText(_filePath, Encoding.UTF8);
            if (string.IsNullOrWhiteSpace(json))
            {
                return LinuxOverlaySettings.Default;
            }

            LinuxOverlaySettingsDto? dto = JsonSerializer.Deserialize<LinuxOverlaySettingsDto>(json, JsonOptions);
            if (dto is null)
            {
                return LinuxOverlaySettings.Default;
            }

            if (!LinuxHotkeyBinding.TryParse(dto.ToggleOverlayHotkey, out LinuxHotkeyBinding overlayHotkey)
                || !LinuxHotkeyBinding.TryParse(dto.ToggleLockHotkey, out LinuxHotkeyBinding lockHotkey)
                || !overlayHotkey.IsValid
                || !lockHotkey.IsValid
                || overlayHotkey == lockHotkey)
            {
                return LinuxOverlaySettings.Default;
            }

            return new LinuxOverlaySettings
            {
                ToggleOverlayHotkey = overlayHotkey,
                ToggleLockHotkey = lockHotkey,
                Opacity = LinuxOverlaySettings.ClampOpacity(dto.Opacity),
            };
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException or NotSupportedException)
        {
            return LinuxOverlaySettings.Default;
        }
    }

    public void Save(LinuxOverlaySettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);

        if (!settings.ToggleOverlayHotkey.IsValid)
        {
            throw new ArgumentException("ToggleOverlayHotkey must have a non-modifier primary key.", nameof(settings));
        }

        if (!settings.ToggleLockHotkey.IsValid)
        {
            throw new ArgumentException("ToggleLockHotkey must have a non-modifier primary key.", nameof(settings));
        }

        if (settings.ToggleOverlayHotkey == settings.ToggleLockHotkey)
        {
            throw new ArgumentException("ToggleOverlayHotkey and ToggleLockHotkey must not be identical.", nameof(settings));
        }

        LinuxOverlaySettings sanitized = settings with
        {
            Opacity = LinuxOverlaySettings.ClampOpacity(settings.Opacity),
        };

        string? directory = Path.GetDirectoryName(_filePath);
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        var dto = new LinuxOverlaySettingsDto
        {
            ToggleOverlayHotkey = sanitized.ToggleOverlayHotkey.FormatDisplay(),
            ToggleLockHotkey = sanitized.ToggleLockHotkey.FormatDisplay(),
            Opacity = sanitized.Opacity,
        };

        File.WriteAllText(_filePath, JsonSerializer.Serialize(dto, JsonOptions), Encoding.UTF8);

        Current = sanitized;
        SettingsChanged?.Invoke(this, sanitized);
    }

    private sealed class LinuxOverlaySettingsDto
    {
        [JsonPropertyName("ToggleOverlayHotkey")]
        public string? ToggleOverlayHotkey { get; set; }

        [JsonPropertyName("ToggleLockHotkey")]
        public string? ToggleLockHotkey { get; set; }

        [JsonPropertyName("Opacity")]
        public double Opacity { get; set; }
    }
}

