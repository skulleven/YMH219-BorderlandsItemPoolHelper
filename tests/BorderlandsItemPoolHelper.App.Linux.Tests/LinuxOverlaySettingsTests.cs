using System;
using System.IO;
using Avalonia.Input;
using BorderlandsItemPoolHelper.App.Linux.Views;
using BorderlandsItemPoolHelper.App.Linux.Wayland;

namespace BorderlandsItemPoolHelper.App.Linux.Tests;

public sealed class LinuxOverlaySettingsTests
{
    [Theory]
    [InlineData(KeyModifiers.Control | KeyModifiers.Shift, Key.O, "Ctrl+Shift+O")]
    [InlineData(KeyModifiers.Alt, Key.F9, "Alt+F9")]
    [InlineData(KeyModifiers.None, Key.F8, "F8")]
    [InlineData(KeyModifiers.Control, Key.D0, "Ctrl+0")]
    public void LinuxHotkeyBinding_FormatDisplay_FormatsModifiersAndKeys(
        KeyModifiers modifiers,
        Key key,
        string expected)
    {
        var binding = new LinuxHotkeyBinding(modifiers, key);
        Assert.Equal(expected, binding.FormatDisplay());
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("Ctrl")]
    [InlineData("Ctrl+Shift")]
    [InlineData("NotAKey")]
    [InlineData("+++")]
    public void LinuxHotkeyBinding_TryParse_RejectsInvalidAndModifierOnlyStrings(string input)
    {
        bool parsed = LinuxHotkeyBinding.TryParse(input, out _);
        Assert.False(parsed);
    }

    [Fact]
    public void LinuxHotkeyBinding_Matches_ChecksModifiersAndKey()
    {
        var binding = new LinuxHotkeyBinding(KeyModifiers.Control | KeyModifiers.Shift, Key.O);

        Assert.True(binding.Matches(KeyModifiers.Control | KeyModifiers.Shift, Key.O));
        Assert.False(binding.Matches(KeyModifiers.Control, Key.O));
        Assert.False(binding.Matches(KeyModifiers.Control | KeyModifiers.Shift, Key.F9));
        Assert.False(binding.Matches(KeyModifiers.None, Key.O));
    }

    [Theory]
    [InlineData(-1.0, 0.20)]
    [InlineData(0.0, 0.20)]
    [InlineData(0.5, 0.5)]
    [InlineData(1.0, 1.0)]
    [InlineData(2.0, 1.0)]
    [InlineData(double.NaN, 0.90)]
    public void LinuxOverlaySettings_ClampOpacity_ClampsRangeAndHandlesNaN(double input, double expected)
    {
        Assert.Equal(expected, LinuxOverlaySettings.ClampOpacity(input), 10);
    }

    [Fact]
    public void LinuxOverlaySettingsStore_SaveAndLoad_RoundTripsHotkeysAndOpacity()
    {
        string path = Path.Combine(Path.GetTempPath(), $"biph-linux-settings-{Guid.NewGuid():N}.json");
        try
        {
            Assert.True(LinuxHotkeyBinding.TryParse("Ctrl+Alt+O", out LinuxHotkeyBinding overlayKey));
            Assert.True(LinuxHotkeyBinding.TryParse("Alt+F9", out LinuxHotkeyBinding lockKey));

            var settings = new LinuxOverlaySettings
            {
                ToggleOverlayHotkey = overlayKey,
                ToggleLockHotkey = lockKey,
                Opacity = 0.42,
            };

            var store = new LinuxOverlaySettingsStore(path);
            store.Save(settings);

            LinuxOverlaySettings loaded = new LinuxOverlaySettingsStore(path).Load();

            Assert.Equal("Ctrl+Alt+O", loaded.ToggleOverlayHotkey.FormatDisplay());
            Assert.Equal("Alt+F9", loaded.ToggleLockHotkey.FormatDisplay());
            Assert.Equal(0.42, loaded.Opacity, 10);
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
    public void LinuxOverlaySettingsStore_CorruptJson_FallsBackToDefaults()
    {
        string path = Path.Combine(Path.GetTempPath(), $"biph-linux-settings-{Guid.NewGuid():N}.json");
        try
        {
            File.WriteAllText(path, "{ this is not valid json ]");

            LinuxOverlaySettings loaded = new LinuxOverlaySettingsStore(path).Load();

            Assert.Equal(LinuxHotkeyBinding.DefaultToggleOverlay, loaded.ToggleOverlayHotkey);
            Assert.Equal(LinuxHotkeyBinding.DefaultToggleLock, loaded.ToggleLockHotkey);
            Assert.Equal(LinuxOverlaySettings.DefaultOpacity, loaded.Opacity, 10);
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
    public void LinuxOverlaySettingsStore_SaveDuplicateHotkeys_ThrowsArgumentException()
    {
        string path = Path.Combine(Path.GetTempPath(), $"biph-linux-settings-{Guid.NewGuid():N}.json");
        try
        {
            Assert.True(LinuxHotkeyBinding.TryParse("Ctrl+Shift+O", out LinuxHotkeyBinding sameKey));
            var store = new LinuxOverlaySettingsStore(path);
            var settings = new LinuxOverlaySettings
            {
                ToggleOverlayHotkey = sameKey,
                ToggleLockHotkey = sameKey,
                Opacity = 1.0,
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
    public void LinuxOverlaySettingsStore_Save_RaisesSettingsChanged()
    {
        string path = Path.Combine(Path.GetTempPath(), $"biph-linux-settings-{Guid.NewGuid():N}.json");
        try
        {
            var store = new LinuxOverlaySettingsStore(path);
            int raised = 0;
            LinuxOverlaySettings? observed = null;

            store.SettingsChanged += (_, s) =>
            {
                raised++;
                observed = s;
            };

            Assert.True(LinuxHotkeyBinding.TryParse("F8", out LinuxHotkeyBinding overlayKey));
            Assert.True(LinuxHotkeyBinding.TryParse("Alt+F9", out LinuxHotkeyBinding lockKey));

            store.Save(new LinuxOverlaySettings
            {
                ToggleOverlayHotkey = overlayKey,
                ToggleLockHotkey = lockKey,
                Opacity = 0.75,
            });

            Assert.Equal(1, raised);
            Assert.NotNull(observed);
            Assert.Equal("F8", observed.ToggleOverlayHotkey.FormatDisplay());
            Assert.Equal("Alt+F9", observed.ToggleLockHotkey.FormatDisplay());
            Assert.Equal(0.75, observed.Opacity, 10);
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
    public void OverlayWindow_ApplyOpacityToBgraBuffer_ScalesPremultipliedChannels()
    {
        byte[] original = [10, 20, 30, 40, 100, 150, 200, 255];

        byte[] full = (byte[])original.Clone();
        OverlayWindow.ApplyOpacityToBgraBuffer(full, 1.0);
        Assert.Equal(original, full);

        byte[] half = (byte[])original.Clone();
        OverlayWindow.ApplyOpacityToBgraBuffer(half, 0.5);

        Assert.Equal(5, half[0]);
        Assert.Equal(10, half[1]);
        Assert.Equal(15, half[2]);
        Assert.Equal(20, half[3]);
        Assert.Equal(50, half[4]);
        Assert.Equal(75, half[5]);
        Assert.Equal(100, half[6]);
        Assert.Equal(128, half[7]);
    }
}

