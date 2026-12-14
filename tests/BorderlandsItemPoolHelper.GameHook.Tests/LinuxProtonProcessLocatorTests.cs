using System;
using BorderlandsItemPoolHelper.GameHook;
using Xunit;

namespace BorderlandsItemPoolHelper.GameHook.Tests;

public sealed class LinuxProtonProcessLocatorTests
{
    [Theory]
    [InlineData("Borderlands2", "Borderlands2.exe")]
    [InlineData("Borderlands2.exe", "Borderlands2.exe")]
    [InlineData("  BORDERLANDS2.EXE  ", "BORDERLANDS2.EXE")]
    public void NormalizeExecutableName_AppendsOrPreservesExeSuffix(string input, string expected)
    {
        string result = LinuxProtonProcessLocator.NormalizeExecutableName(input);
        Assert.Equal(expected, result);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(".exe")]
    public void NormalizeExecutableName_InvalidInput_ThrowsArgumentException(string input)
    {
        Assert.Throws<ArgumentException>(() => LinuxProtonProcessLocator.NormalizeExecutableName(input));
    }

    [Theory]
    [InlineData("Z:\\home\\user\\.local\\share\\Steam\\steamapps\\common\\Borderlands 2\\Binaries\\Win32\\Borderlands2.exe\0-NoLauncher\0")]
    [InlineData("/home/user/.steam/steam/steamapps/common/Borderlands 2/Binaries/Win32/Borderlands2.exe\0")]
    [InlineData("C:\\Games\\Borderlands2.exe\0")]
    [InlineData("Borderlands2.exe\0-windowed\0")]
    public void IsProtonWindowsCommandLine_ProtonWindowsExecutable_ReturnsTrue(string cmdline)
    {
        bool result = LinuxProtonProcessLocator.IsProtonWindowsCommandLine(cmdline, "Borderlands2.exe");
        Assert.True(result);
    }

    [Theory]
    [InlineData("/home/user/.steam/steam/steamapps/common/Borderlands 2/Borderlands2\0-NoLauncher\0")]
    [InlineData("/home/user/.steam/steam/steamapps/common/Borderlands 2/Borderlands2.x86_64\0")]
    [InlineData("/usr/bin/python3\0/home/user/.steam/steam/steamapps/common/Proton - Experimental/proton\0waitforexitandrun\0Borderlands2.exe\0")]
    [InlineData("/home/user/.local/share/Steam/ubuntu12_32/reaper\0SteamLaunch\0AppId=49520\0--\0Borderlands2.exe\0")]
    [InlineData("/usr/bin/wine64-preloader\0Borderlands2.exe\0")]
    [InlineData("Z:\\Games\\FakeBorderlands2.exe\0")]
    [InlineData("")]
    [InlineData("\0\0")]
    public void IsProtonWindowsCommandLine_NativeOrWrapperOrInvalid_ReturnsFalse(string cmdline)
    {
        bool result = LinuxProtonProcessLocator.IsProtonWindowsCommandLine(cmdline, "Borderlands2.exe");
        Assert.False(result);
    }

    [Fact]
    public void ParseProcMapsForPeModule_ContiguousProtonMappings_ReturnsFullBaseAndSize()
    {
        const string maps = """
            00400000-00401000 r--p 00000000 08:02 1234567 /home/user/.local/share/Steam/steamapps/common/Borderlands 2/Binaries/Win32/Borderlands2.exe
            00401000-01600000 r-xp 00001000 08:02 1234567 /home/user/.local/share/Steam/steamapps/common/Borderlands 2/Binaries/Win32/Borderlands2.exe
            01600000-01c00000 r--p 01200000 08:02 1234567 /home/user/.local/share/Steam/steamapps/common/Borderlands 2/Binaries/Win32/Borderlands2.exe
            01c00000-01f00000 rw-p 01800000 08:02 1234567 /home/user/.local/share/Steam/steamapps/common/Borderlands 2/Binaries/Win32/Borderlands2.exe
            7f1234000000-7f1234050000 r-xp 00000000 08:02 999999 /usr/lib/x86_64-linux-gnu/libc.so.6
            """;

        (nint BaseAddress, int ModuleSize)? result = LinuxProtonProcessLocator.ParseProcMapsForPeModule(maps, "Borderlands2.exe");

        Assert.NotNull(result);
        Assert.Equal((nint)0x00400000, result.Value.BaseAddress);
        Assert.Equal(0x01F00000 - 0x00400000, result.Value.ModuleSize);
    }

    [Fact]
    public void ParseProcMapsForPeModule_NativeLinuxElfOnly_ReturnsNull()
    {
        const string maps = """
            00400000-01800000 r-xp 00000000 08:02 1234567 /home/user/.local/share/Steam/steamapps/common/Borderlands 2/Borderlands2
            7f1234000000-7f1234050000 r-xp 00000000 08:02 999999 /usr/lib/x86_64-linux-gnu/libc.so.6
            """;

        (nint BaseAddress, int ModuleSize)? result = LinuxProtonProcessLocator.ParseProcMapsForPeModule(maps, "Borderlands2.exe");

        Assert.Null(result);
    }

    [Fact]
    public void ParseProcMapsForPeModule_EmptyOrMalformedLines_ReturnsNull()
    {
        const string maps = """
            not-a-valid-line
            00400000-00401000 r--p 00000000 00:00 0
            7fff00000000-7fff00021000 rw-p 00000000 00:00 0 [stack]
            """;

        (nint BaseAddress, int ModuleSize)? result = LinuxProtonProcessLocator.ParseProcMapsForPeModule(maps, "Borderlands2.exe");

        Assert.Null(result);
    }

    [Fact]
    public void ParseProcMapsForPeModule_PathWithSpaces_MatchesExecutable()
    {
        const string maps = "00400000-00500000 r-xp 00000000 08:02 42 /mnt/My Steam Library/steamapps/common/Borderlands 2/Binaries/Win32/Borderlands2.exe\n";

        (nint BaseAddress, int ModuleSize)? result = LinuxProtonProcessLocator.ParseProcMapsForPeModule(maps, "Borderlands2.exe");

        Assert.NotNull(result);
        Assert.Equal((nint)0x00400000, result.Value.BaseAddress);
        Assert.Equal(0x00100000, result.Value.ModuleSize);
    }
}

