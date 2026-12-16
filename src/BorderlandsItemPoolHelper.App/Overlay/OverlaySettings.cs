using System;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Windows.Forms;

namespace BorderlandsItemPoolHelper.App.Overlay;

public readonly record struct HotkeyBinding(Keys Modifiers, Keys Key)
{
    public const uint ModAlt = 0x0001u;
    public const uint ModControl = 0x0002u;
    public const uint ModShift = 0x0004u;
    public const uint ModWin = 0x0008u;

    public static HotkeyBinding DefaultToggleOverlay => new(Keys.Control | Keys.Shift, Keys.O);

    public static HotkeyBinding DefaultToggleLock => new(Keys.Control | Keys.Shift, Keys.L);

    public static bool IsModifierOnlyKey(Keys key) => key switch
    {
        Keys.None
        or Keys.ControlKey
        or Keys.ShiftKey
        or Keys.Menu
        or Keys.LControlKey
        or Keys.RControlKey
        or Keys.LShiftKey
        or Keys.RShiftKey
        or Keys.LMenu
        or Keys.RMenu
        or Keys.LWin
        or Keys.RWin
        or Keys.Control
        or Keys.Shift
        or Keys.Alt => true,
        _ => false,
    };

    public bool IsValid => !IsModifierOnlyKey(Key & Keys.KeyCode);

    public uint ToWin32Modifiers()
    {
        uint result = 0u;
        if ((Modifiers & Keys.Alt) != 0)
        {
            result |= ModAlt;
        }

        if ((Modifiers & Keys.Control) != 0)
        {
            result |= ModControl;
        }

        if ((Modifiers & Keys.Shift) != 0)
        {
            result |= ModShift;
        }

        if ((Modifiers & (Keys.LWin | Keys.RWin)) != 0)
        {
            result |= ModWin;
        }

        return result;
    }

    public uint ToWin32VirtualKey() => (uint)(Key & Keys.KeyCode);

    public string FormatDisplay()
    {
        var builder = new StringBuilder(32);
        if ((Modifiers & Keys.Control) != 0)
        {
            builder.Append("Ctrl+");
        }

        if ((Modifiers & Keys.Alt) != 0)
        {
            builder.Append("Alt+");
        }

        if ((Modifiers & Keys.Shift) != 0)
        {
            builder.Append("Shift+");
        }

        if ((Modifiers & (Keys.LWin | Keys.RWin)) != 0)
        {
            builder.Append("Win+");
        }

        builder.Append(FormatPrimaryKey(Key & Keys.KeyCode));
        return builder.ToString();
    }

    public static bool TryParse(string? text, out HotkeyBinding binding)
    {
        binding = default;
        if (string.IsNullOrWhiteSpace(text))
        {
            return false;
        }

        string[] tokens = text.Split('+');
        Keys modifiers = Keys.None;
        Keys? primaryKey = null;

        foreach (string rawToken in tokens)
        {
            string token = rawToken.Trim();
            if (token.Length == 0)
            {
                return false;
            }

            if (TryParseModifier(token, out Keys modifier))
            {
                if ((modifiers & modifier) != 0)
                {
                    return false;
                }

                modifiers |= modifier;
                continue;
            }

            Keys? key = ParsePrimaryKey(token);
            if (key is null || primaryKey is not null)
            {
                return false;
            }

            primaryKey = key.Value;
        }

        if (primaryKey is null || IsModifierOnlyKey(primaryKey.Value))
        {
            return false;
        }

        binding = new HotkeyBinding(modifiers, primaryKey.Value);
        return true;
    }

    public override string ToString() => FormatDisplay();

    private static bool TryParseModifier(string token, out Keys modifier)
    {
        modifier = Keys.None;
        switch (token.ToUpperInvariant())
        {
            case "CTRL":
            case "CONTROL":
                modifier = Keys.Control;
                return true;
            case "ALT":
                modifier = Keys.Alt;
                return true;
            case "SHIFT":
                modifier = Keys.Shift;
                return true;
            case "WIN":
            case "WINDOWS":
            case "LWIN":
            case "RWIN":
                modifier = Keys.LWin;
                return true;
            default:
                return false;
        }
    }

    private static Keys? ParsePrimaryKey(string token)
    {
        string upper = token.ToUpperInvariant();
        if (upper.Length == 1)
        {
            char c = upper[0];
            if (c is >= 'A' and <= 'Z')
            {
                return Keys.A + (c - 'A');
            }

            if (c is >= '0' and <= '9')
            {
                return Keys.D0 + (c - '0');
            }

            return null;
        }

        if (upper.Length >= 2 && upper[0] == 'F'
            && int.TryParse(upper.AsSpan(1), NumberStyles.None, CultureInfo.InvariantCulture, out int fnNumber)
            && fnNumber is >= 1 and <= 24)
        {
            return Keys.F1 + (fnNumber - 1);
        }

        Keys? mapped = upper switch
        {
            "SPACE" => Keys.Space,
            "TAB" => Keys.Tab,
            "ENTER" or "RETURN" => Keys.Enter,
            "ESC" or "ESCAPE" => Keys.Escape,
            "BACKSPACE" => Keys.Back,
            "DELETE" or "DEL" => Keys.Delete,
            "INSERT" or "INS" => Keys.Insert,
            "HOME" => Keys.Home,
            "END" => Keys.End,
            "PAGEUP" or "PGUP" => Keys.PageUp,
            "PAGEDOWN" or "PGDN" => Keys.PageDown,
            "UP" => Keys.Up,
            "DOWN" => Keys.Down,
            "LEFT" => Keys.Left,
            "RIGHT" => Keys.Right,
            _ => null,
        };
        if (mapped is not null)
        {
            return mapped;
        }

        if (!int.TryParse(token, NumberStyles.Integer, CultureInfo.InvariantCulture, out _)
            && Enum.TryParse<Keys>(token, ignoreCase: true, out Keys parsed))
        {
            Keys keyCode = parsed & Keys.KeyCode;
            if (!IsModifierOnlyKey(keyCode))
            {
                return keyCode;
            }
        }

        return null;
    }

    private static string FormatPrimaryKey(Keys key) => key switch
    {
        >= Keys.D0 and <= Keys.D9 => ((char)('0' + (key - Keys.D0))).ToString(),
        Keys.Space => "Space",
        Keys.Tab => "Tab",
        Keys.Enter => "Enter",
        Keys.Escape => "Esc",
        Keys.Back => "Backspace",
        Keys.Delete => "Delete",
        Keys.Insert => "Insert",
        Keys.Home => "Home",
        Keys.End => "End",
        Keys.PageUp => "PageUp",
        Keys.PageDown => "PageDown",
        Keys.Up => "Up",
        Keys.Down => "Down",
        Keys.Left => "Left",
        Keys.Right => "Right",
        _ => key.ToString(),
    };
}

public sealed record OverlaySettings
{
    public const double DefaultOpacity = 0.90;
    public const double MinOpacity = 0.20;
    public const double MaxOpacity = 1.00;

    public HotkeyBinding ToggleOverlayHotkey { get; init; } = HotkeyBinding.DefaultToggleOverlay;

    public HotkeyBinding ToggleLockHotkey { get; init; } = HotkeyBinding.DefaultToggleLock;

    public double Opacity { get; init; } = DefaultOpacity;

    public static OverlaySettings Default => new();

    public static double ClampOpacity(double opacity) =>
        double.IsNaN(opacity) || double.IsInfinity(opacity)
            ? DefaultOpacity
            : Math.Clamp(opacity, MinOpacity, MaxOpacity);
}

public sealed class OverlaySettingsStore
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.Never,
    };

    private readonly string _filePath;

    public OverlaySettingsStore(string? filePath = null)
    {
        _filePath = string.IsNullOrWhiteSpace(filePath)
            ? Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "BorderlandsItemPoolHelper",
                "overlay.settings.json")
            : filePath;

        Current = Load();
    }

    public OverlaySettings Current { get; private set; }

    public event EventHandler<OverlaySettings>? SettingsChanged;

    public OverlaySettings Load()
    {
        try
        {
            if (!File.Exists(_filePath))
            {
                return OverlaySettings.Default;
            }

            string json = File.ReadAllText(_filePath, Encoding.UTF8);
            if (string.IsNullOrWhiteSpace(json))
            {
                return OverlaySettings.Default;
            }

            OverlaySettingsDto? dto = JsonSerializer.Deserialize<OverlaySettingsDto>(json, JsonOptions);
            if (dto is null)
            {
                return OverlaySettings.Default;
            }

            if (!HotkeyBinding.TryParse(dto.ToggleOverlayHotkey, out HotkeyBinding overlayHotkey)
                || !HotkeyBinding.TryParse(dto.ToggleLockHotkey, out HotkeyBinding lockHotkey)
                || !overlayHotkey.IsValid
                || !lockHotkey.IsValid
                || overlayHotkey == lockHotkey)
            {
                return OverlaySettings.Default;
            }

            return new OverlaySettings
            {
                ToggleOverlayHotkey = overlayHotkey,
                ToggleLockHotkey = lockHotkey,
                Opacity = OverlaySettings.ClampOpacity(dto.Opacity),
            };
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException or NotSupportedException)
        {
            return OverlaySettings.Default;
        }
    }

    public void Save(OverlaySettings settings)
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

        OverlaySettings sanitized = settings with
        {
            Opacity = OverlaySettings.ClampOpacity(settings.Opacity),
        };

        string? directory = Path.GetDirectoryName(_filePath);
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        var dto = new OverlaySettingsDto
        {
            ToggleOverlayHotkey = sanitized.ToggleOverlayHotkey.FormatDisplay(),
            ToggleLockHotkey = sanitized.ToggleLockHotkey.FormatDisplay(),
            Opacity = sanitized.Opacity,
        };

        File.WriteAllText(_filePath, JsonSerializer.Serialize(dto, JsonOptions), Encoding.UTF8);

        Current = sanitized;
        SettingsChanged?.Invoke(this, sanitized);
    }

    private sealed class OverlaySettingsDto
    {
        [JsonPropertyName("ToggleOverlayHotkey")]
        public string? ToggleOverlayHotkey { get; set; }

        [JsonPropertyName("ToggleLockHotkey")]
        public string? ToggleLockHotkey { get; set; }

        [JsonPropertyName("Opacity")]
        public double Opacity { get; set; }
    }
}

