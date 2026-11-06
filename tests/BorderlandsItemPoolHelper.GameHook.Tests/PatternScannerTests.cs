using System;
using BorderlandsItemPoolHelper.GameHook;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Win32.SafeHandles;
using Xunit;

namespace BorderlandsItemPoolHelper.GameHook.Tests;

public sealed class PatternScannerTests
{
    [Fact]
    public void Find_ExactMatchAtStart_ReturnsZero()
    {
        byte[] module = [0x8B, 0x01, 0x02, 0x03, 0x04];

        nint? result = PatternScanner.Find(module, "8B 01 02");

        Assert.Equal((nint)0, result);
    }

    [Fact]
    public void Find_ExactMatchInMiddle_ReturnsIndex()
    {
        byte[] module = [0x00, 0x11, 0x8B, 0x01, 0x02, 0x33];

        nint? result = PatternScanner.Find(module, "8B 01 02");

        Assert.Equal((nint)2, result);
    }

    [Fact]
    public void Find_ExactMatchAtLastValidIndex_ReturnsIndex()
    {
        byte[] module = [0x00, 0x11, 0x22, 0x8B, 0x01, 0x02];

        nint? result = PatternScanner.Find(module, "8B 01 02");

        Assert.Equal((nint)3, result);
    }

    [Fact]
    public void Find_WildcardDoubleQuestion_MatchArbitraryBytes()
    {
        byte[] module = [0x8B, 0xAA, 0xBB, 0x01];

        nint? result = PatternScanner.Find(module, "8B ?? ?? 01");

        Assert.Equal((nint)0, result);
    }

    [Fact]
    public void Find_WildcardSingleQuestion_MatchArbitraryBytes()
    {
        byte[] module = [0x8B, 0xAA, 0xBB, 0x01];

        nint? result = PatternScanner.Find(module, "8B ? ? 01");

        Assert.Equal((nint)0, result);
    }

    [Fact]
    public void Find_NotFound_ReturnsNull()
    {
        byte[] module = [0x8B, 0x01, 0x02, 0x03];

        nint? result = PatternScanner.Find(module, "8B 09 09");

        Assert.Null(result);
    }

    [Fact]
    public void Find_ModuleShorterThanPattern_ReturnsNull()
    {
        byte[] module = [0x8B, 0x01];

        nint? result = PatternScanner.Find(module, "8B 01 02 03");

        Assert.Null(result);
    }

    [Theory]
    [InlineData("8B ZZ 01")]
    [InlineData("8B 1")]
    [InlineData("8B 123")]
    public void Find_MalformedPattern_ThrowsFormatException(string pattern)
    {
        byte[] module = [0x8B, 0x01, 0x02, 0x03];

        Assert.Throws<FormatException>(() => PatternScanner.Find(module, pattern));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Find_NullOrBlankPattern_ThrowsArgumentException(string? pattern)
    {
        byte[] module = [0x8B, 0x01];

        Assert.ThrowsAny<ArgumentException>(() => PatternScanner.Find(module, pattern!));
    }

    [Fact]
    public void Win32ProcessMemory_NullHandle_ThrowsArgumentNullException()
    {
        Assert.Throws<ArgumentNullException>(() => new Win32ProcessMemory(null!, 0x400000, 0x1000));
    }

    [Fact]
    public void Win32ProcessMemory_InvalidHandle_ThrowsArgumentException()
    {
        using var invalid = new SafeProcessHandle(IntPtr.Zero, ownsHandle: false);
        Assert.Throws<ArgumentException>(() => new Win32ProcessMemory(invalid, 0x400000, 0x1000));
    }

    [Fact]
    public void Win32ProcessLocator_NullLogger_ThrowsArgumentNullException()
    {
        Assert.Throws<ArgumentNullException>(() => new Win32ProcessLocator(null!));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Win32ProcessLocator_NullOrBlankProcessName_ThrowsArgumentException(string? processName)
    {
        var locator = new Win32ProcessLocator(NullLogger<Win32ProcessLocator>.Instance);

        Assert.ThrowsAny<ArgumentException>(() => locator.TryAttach(processName!));
    }

    [Fact]
    public void Win32ProcessLocator_NonExistentProcess_ReturnsNull()
    {
        var locator = new Win32ProcessLocator(NullLogger<Win32ProcessLocator>.Instance);

        using IProcessMemory? result = locator.TryAttach("__definitely_not_a_real_process_zzz__");

        Assert.Null(result);
    }
}

