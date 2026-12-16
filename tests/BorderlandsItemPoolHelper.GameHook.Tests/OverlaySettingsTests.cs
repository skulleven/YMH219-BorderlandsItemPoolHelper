using System;
using System.IO;
using System.Windows.Forms;
using BorderlandsItemPoolHelper.App.Overlay;

namespace BorderlandsItemPoolHelper.GameHook.Tests;

public sealed class OverlaySettingsTests
{
    [Theory]
    [InlineData("Ctrl+Shift+O", "Ctrl+Shift+O")]
    [InlineData("Alt+F9", "Alt+F9")]
    [InlineData("F8", "F8")]
    [InlineData("Ctrl+0", "Ctrl+0")]
    public void HotkeyBinding_FormatDisplay_FormatsModifiersAndKeys(string input, string expected)
    {
        Assert.True(HotkeyBinding.TryParse(input, out HotkeyBinding binding), $"Expected '{input}' to parse.");
        Assert.Equal(expected, binding.FormatDisplay());
    }

    [Theory]
    [InlineData("Ctrl+Shift+O")]
    [InlineData("ctrl+shift+o")]
    [InlineData("CTRL+SHIFT+O")]
    [InlineData("  Ctrl+Shift+O  ")]
    [InlineData("Alt+F9")]
    [InlineData("alt+f9")]
    [InlineData("F8")]
    [InlineData("f8")]
    [InlineData("Ctrl+0")]
    [InlineData("ctrl + 0")]
    [InlineData("Ctrl+Shift+Space")]
    [InlineData("Shift+Tab")]
    public void HotkeyBinding_TryParse_ParsesValidCombinations(string input)
    {
        Assert.True(HotkeyBinding.TryParse(input, out HotkeyBinding binding), $"Expected '{input}' to parse.");
        Assert.True(binding.IsValid);
        Assert.False(string.IsNullOrWhiteSpace(binding.FormatDisplay()));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("Ctrl")]
    [InlineData("Ctrl+Shift")]
    [InlineData("NotAKey")]
    [InlineData("Ctrl+Invalid")]
    [InlineData("Ctrl+Ctrl")]
    [InlineData("+++")]
    public void HotkeyBinding_TryParse_RejectsInvalidAndModifierOnlyStrings(string input)
    {
        Assert.False(HotkeyBinding.TryParse(input, out _), $"Expected '{input}' to be rejected.");
    }

    [Fact]
    public void HotkeyBinding_ToWin32ModifiersAndVirtualKey_MapsCorrectly()
    {
        Assert.True(HotkeyBinding.TryParse("Ctrl+Shift+O", out HotkeyBinding ctrlShiftO));
        Assert.Equal(0x0006u, ctrlShiftO.ToWin32Modifiers());
        Assert.Equal(HotkeyBinding.ModControl | HotkeyBinding.ModShift, ctrlShiftO.ToWin32Modifiers());
        Assert.Equal(0x4Fu, ctrlShiftO.ToWin32VirtualKey());

        Assert.True(HotkeyBinding.TryParse("Alt+F9", out HotkeyBinding altF9));
        Assert.Equal(0x0001u, altF9.ToWin32Modifiers());
        Assert.Equal(HotkeyBinding.ModAlt, altF9.ToWin32Modifiers());
        Assert.Equal(0x78u, altF9.ToWin32VirtualKey());
    }

    [Theory]
    [InlineData(0.0, 0.20)]
    [InlineData(1.5, 1.00)]
    [InlineData(0.65, 0.65)]
    [InlineData(double.NaN, 0.90)]
    [InlineData(-1.0, 0.20)]
    [InlineData(0.10, 0.20)]
    [InlineData(2.0, 1.00)]
    public void OverlaySettings_ClampOpacity_ClampsToValidRange(double input, double expected)
    {
        Assert.Equal(expected, OverlaySettings.ClampOpacity(input), 10);
    }

    [Fact]
    public void OverlaySettingsStore_SaveAndLoad_RoundTripsHotkeysAndOpacity()
    {
        string path = Path.Combine(Path.GetTempPath(), $"biph-overlay-{Guid.NewGuid():N}.json");
        try
        {
            Assert.True(HotkeyBinding.TryParse("Ctrl+Alt+O", out HotkeyBinding overlayKey));
            Assert.True(HotkeyBinding.TryParse("Alt+F9", out HotkeyBinding lockKey));

            var original = new OverlaySettings
            {
                ToggleOverlayHotkey = overlayKey,
                ToggleLockHotkey = lockKey,
                Opacity = 0.65,
            };

            var store = new OverlaySettingsStore(path);
            store.Save(original);

            Assert.True(File.Exists(path));

            OverlaySettings reloaded = new OverlaySettingsStore(path).Load();

            Assert.Equal("Ctrl+Alt+O", reloaded.ToggleOverlayHotkey.FormatDisplay());
            Assert.Equal("Alt+F9", reloaded.ToggleLockHotkey.FormatDisplay());
            Assert.Equal(0.65, reloaded.Opacity, 10);
        }
        finally
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
    }

    [Fact]
    public void OverlaySettingsStore_CorruptJson_FallsBackToDefaults()
    {
        string path = Path.Combine(Path.GetTempPath(), $"biph-overlay-{Guid.NewGuid():N}.json");
        try
        {
            File.WriteAllText(path, "{ this is : not valid json ][");

            OverlaySettings reloaded = new OverlaySettingsStore(path).Load();

            Assert.Equal(HotkeyBinding.DefaultToggleOverlay, reloaded.ToggleOverlayHotkey);
            Assert.Equal(HotkeyBinding.DefaultToggleLock, reloaded.ToggleLockHotkey);
            Assert.Equal(OverlaySettings.DefaultOpacity, reloaded.Opacity, 10);
        }
        finally
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
    }

    [Fact]
    public void OverlaySettingsStore_SaveDuplicateHotkeys_ThrowsArgumentException()
    {
        string path = Path.Combine(Path.GetTempPath(), $"biph-overlay-{Guid.NewGuid():N}.json");
        try
        {
            Assert.True(HotkeyBinding.TryParse("Ctrl+Shift+O", out HotkeyBinding sameKey));
            var store = new OverlaySettingsStore(path);
            var settings = new OverlaySettings
            {
                ToggleOverlayHotkey = sameKey,
                ToggleLockHotkey = sameKey,
                Opacity = 0.90,
            };

            Assert.Throws<ArgumentException>(() => store.Save(settings));
        }
        finally
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
    }

    [Fact]
    public void OverlaySettingsStore_Save_RaisesSettingsChangedEvent()
    {
        string path = Path.Combine(Path.GetTempPath(), $"biph-overlay-{Guid.NewGuid():N}.json");
        try
        {
            Assert.True(HotkeyBinding.TryParse("Ctrl+Shift+O", out HotkeyBinding overlayKey));
            Assert.True(HotkeyBinding.TryParse("Alt+F9", out HotkeyBinding lockKey));

            var store = new OverlaySettingsStore(path);
            int raised = 0;
            OverlaySettings? received = null;
            store.SettingsChanged += (_, s) =>
            {
                raised++;
                received = s;
            };

            var settings = new OverlaySettings
            {
                ToggleOverlayHotkey = overlayKey,
                ToggleLockHotkey = lockKey,
                Opacity = 0.75,
            };

            store.Save(settings);

            Assert.Equal(1, raised);
            Assert.NotNull(received);
            Assert.Equal(0.75, received.Opacity, 10);
            Assert.Equal("Alt+F9", received.ToggleLockHotkey.FormatDisplay());
        }
        finally
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
    }
}

