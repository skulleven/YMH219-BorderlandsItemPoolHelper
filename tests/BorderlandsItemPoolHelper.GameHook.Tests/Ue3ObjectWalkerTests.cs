using System;
using BorderlandsItemPoolHelper.GameHook;
using Xunit;

namespace BorderlandsItemPoolHelper.GameHook.Tests;

public sealed class Ue3ObjectWalkerTests
{
    private const int GObjectsOffset = 0x100;
    private const int GNamesOffset = 0x200;
    private const uint GObjectsTArrayAddr = 0x30000;
    private const uint GNamesTArrayAddr = 0x40000;
    private const uint NameArrayAddr = 0x42000;
    private const uint ObjectArrayAddr = 0x48000;
    private const uint ObjectPoolStart = 0x50000;
    private const uint NamePoolStart = 0x60000;

    [Fact]
    public void FindPersistentMapCode_FindsGlacialP_AndIgnoresMenuMap()
    {
        using var memory = BuildStandardMemory("Glacial_P");
        var walker = new Ue3ObjectWalker(memory, new GameHookOptions());

        Assert.Equal("Glacial_P", walker.FindPersistentMapCode());
    }

    [Fact]
    public void FindPersistentMapCode_OnlyMenuMap_ReturnsNull()
    {
        using var memory = BuildStandardMemory("Glacial_P", overrideObjectCount: 1);
        var walker = new Ue3ObjectWalker(memory, new GameHookOptions());

        Assert.Null(walker.FindPersistentMapCode());
    }

    [Fact]
    public void FindPersistentMapCode_GarbageObjectCountAboveMax_ReturnsNullWithoutThrowing()
    {
        using var memory = BuildStandardMemory("Glacial_P");
        memory.WriteInt32((nint)(GObjectsTArrayAddr + 4), Ue3ObjectWalker.MaxTArrayCount + 500);
        var walker = new Ue3ObjectWalker(memory, new GameHookOptions());

        Assert.Empty(walker.EnumerateObjects());
        Assert.Null(walker.FindPersistentMapCode());
    }

    [Fact]
    public void ReadName_OutOfBoundsOrNegative_ReturnsNull()
    {
        using var memory = BuildStandardMemory("Glacial_P");
        var walker = new Ue3ObjectWalker(memory, new GameHookOptions());

        Assert.Null(walker.ReadName(-1));
        Assert.Null(walker.ReadName(999));
        Assert.Equal("Glacial_P", walker.ReadName(4));
    }

    [Fact]
    public void Constructor_MissingGObjectsSignature_ThrowsInvalidOperationException()
    {
        using var memory = BuildStandardMemory("Glacial_P");
        memory.WriteBytes(memory.MainModuleBase + GObjectsOffset, stackalloc byte[5]);

        var ex = Assert.Throws<InvalidOperationException>(() => new Ue3ObjectWalker(memory, new GameHookOptions()));
        Assert.Contains("GObjects", ex.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Constructor_MissingGNamesSignature_ThrowsInvalidOperationException()
    {
        using var memory = BuildStandardMemory("Glacial_P");
        memory.WriteBytes(memory.MainModuleBase + GNamesOffset, stackalloc byte[5]);

        var ex = Assert.Throws<InvalidOperationException>(() => new Ue3ObjectWalker(memory, new GameHookOptions()));
        Assert.Contains("GNames", ex.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void FindPersistentMapCode_NestedUnderTheWorld_FindsOuterPackageMapCode()
    {
        using var memory = BuildStandardMemory("SouthernShelf_P");

        uint entryAddr = NamePoolStart + (5 * 64);
        memory.WriteUInt32((nint)(NameArrayAddr + (5 * 4)), entryAddr);
        memory.WriteAsciiZ((nint)entryAddr + 16, "TheWorld");
        memory.WriteInt32((nint)(GNamesTArrayAddr + 4), 6);

        var theWorldAddr = (nint)(ObjectPoolStart + 0x600);
        var realOuterAddr = (nint)(ObjectPoolStart + 0x400);

        WriteObject(memory, theWorldAddr, nameIndex: 5, classAddr: 0, outerAddr: realOuterAddr);
        memory.WriteUInt32((nint)(ObjectPoolStart + 0x500 + 40), (uint)theWorldAddr);

        var walker = new Ue3ObjectWalker(memory, new GameHookOptions());

        Assert.Equal("SouthernShelf_P", walker.FindPersistentMapCode());
    }

    [Fact]
    public void FindPersistentMapCode_CircularOuterChain_ReturnsNullWithoutInfiniteLoop()
    {
        using var memory = BuildStandardMemory("Glacial_P");

        memory.WriteUInt32((nint)(ObjectPoolStart + 0x400 + 40), ObjectPoolStart + 0x500);

        var walker = new Ue3ObjectWalker(memory, new GameHookOptions());

        Assert.Null(walker.FindPersistentMapCode());
    }

    [Fact]
    public void FindPersistentMapCode_MultipleMapsInGObjects_ReturnsNewestMap()
    {
        using var memory = BuildStandardMemory("Grass_Lynchwood_P");

        uint newMapNameAddr = NamePoolStart + (5 * 64);
        memory.WriteUInt32((nint)(NameArrayAddr + (5 * 4)), newMapNameAddr);
        memory.WriteAsciiZ((nint)newMapNameAddr + 16, "Sanctuary_P");
        memory.WriteInt32((nint)(GNamesTArrayAddr + 4), 6);

        uint levelClassAddr = ObjectPoolStart + 0x100;
        var newOuterAddr = (nint)(ObjectPoolStart + 0x700);
        var newLevelAddr = (nint)(ObjectPoolStart + 0x800);
        WriteObject(memory, newOuterAddr, nameIndex: 5, classAddr: 0, outerAddr: 0);
        WriteObject(memory, newLevelAddr, nameIndex: 2, classAddr: (nint)levelClassAddr, outerAddr: newOuterAddr);

        memory.WriteUInt32((nint)(ObjectArrayAddr + (2 * 4)), (uint)newLevelAddr);
        memory.WriteInt32((nint)(GObjectsTArrayAddr + 4), 3);

        var walker = new Ue3ObjectWalker(memory, new GameHookOptions());

        Assert.Equal("Sanctuary_P", walker.FindPersistentMapCode());
    }

    [Fact]
    public void NormalizeProcessName_StripsExeSuffixAndRejectsEmpty()
    {
        Assert.Equal("Borderlands2", Win32ProcessLocator.NormalizeProcessName("Borderlands2"));
        Assert.Equal("Borderlands2", Win32ProcessLocator.NormalizeProcessName("  Borderlands2.exe "));
        Assert.Equal("BORDERLANDS2", Win32ProcessLocator.NormalizeProcessName("BORDERLANDS2.EXE"));
        Assert.Throws<ArgumentException>(() => Win32ProcessLocator.NormalizeProcessName(".exe"));
    }

    internal static FakeProcessMemory BuildStandardMemory(string outerMapName, int? overrideObjectCount = null)
    {
        ArgumentNullException.ThrowIfNull(outerMapName);

        var memory = new FakeProcessMemory();
        WriteSignatures(memory);
        WriteNames(memory, outerMapName);
        WriteObjects(memory, overrideObjectCount);
        return memory;
    }

    internal static void OverwriteOuterMapName(FakeProcessMemory memory, string outerMapName)
    {
        ArgumentNullException.ThrowIfNull(memory);
        ArgumentNullException.ThrowIfNull(outerMapName);

        uint entryAddr = NamePoolStart + (4 * 64);
        memory.WriteAsciiZ((nint)entryAddr + 16, outerMapName);
    }

    private static void WriteSignatures(FakeProcessMemory memory)
    {
        var gobjects = memory.MainModuleBase + GObjectsOffset;
        var gnames = memory.MainModuleBase + GNamesOffset;

        Span<byte> gobjectsSig = stackalloc byte[9];
        gobjectsSig[0] = 0x8B;
        gobjectsSig[1] = 0x0D;
        BitConverter.TryWriteBytes(gobjectsSig.Slice(2, 4), GObjectsTArrayAddr);
        gobjectsSig[6] = 0x8B;
        gobjectsSig[7] = 0x34;
        gobjectsSig[8] = 0xB9;
        memory.WriteBytes(gobjects, gobjectsSig);

        Span<byte> gnamesSig = stackalloc byte[11];
        gnamesSig[0] = 0x8B;
        gnamesSig[1] = 0x0D;
        BitConverter.TryWriteBytes(gnamesSig.Slice(2, 4), GNamesTArrayAddr);
        gnamesSig[6] = 0x83;
        gnamesSig[7] = 0x3C;
        gnamesSig[8] = 0x81;
        gnamesSig[9] = 0x00;
        gnamesSig[10] = 0x74;
        memory.WriteBytes(gnames, gnamesSig);
    }

    private static void WriteNames(FakeProcessMemory memory, string outerMapName)
    {
        string[] names = ["None", "Level", "PersistentLevel", "MenuMap_P", outerMapName];
        memory.WriteUInt32((nint)GNamesTArrayAddr, NameArrayAddr);
        memory.WriteInt32((nint)(GNamesTArrayAddr + 4), names.Length);

        for (var i = 0; i < names.Length; i++)
        {
            uint entryAddr = NamePoolStart + (uint)(i * 64);
            memory.WriteUInt32((nint)(NameArrayAddr + (uint)(i * 4)), entryAddr);
            memory.WriteAsciiZ((nint)entryAddr + 16, names[i]);
        }
    }

    private static void WriteObjects(FakeProcessMemory memory, int? overrideObjectCount)
    {
        var levelClassAddr = (nint)(ObjectPoolStart + 0x100);
        var menuOuterAddr = (nint)(ObjectPoolStart + 0x200);
        var menuPersistentLevelAddr = (nint)(ObjectPoolStart + 0x300);
        var realOuterAddr = (nint)(ObjectPoolStart + 0x400);
        var realPersistentLevelAddr = (nint)(ObjectPoolStart + 0x500);

        WriteObject(memory, levelClassAddr, nameIndex: 1, classAddr: 0, outerAddr: 0);
        WriteObject(memory, menuOuterAddr, nameIndex: 3, classAddr: 0, outerAddr: 0);
        WriteObject(memory, menuPersistentLevelAddr, nameIndex: 2, classAddr: levelClassAddr, outerAddr: menuOuterAddr);
        WriteObject(memory, realOuterAddr, nameIndex: 4, classAddr: 0, outerAddr: 0);
        WriteObject(memory, realPersistentLevelAddr, nameIndex: 2, classAddr: levelClassAddr, outerAddr: realOuterAddr);

        var count = overrideObjectCount ?? 2;
        memory.WriteUInt32((nint)GObjectsTArrayAddr, ObjectArrayAddr);
        memory.WriteInt32((nint)(GObjectsTArrayAddr + 4), count);

        memory.WriteUInt32((nint)ObjectArrayAddr, (uint)menuPersistentLevelAddr);
        memory.WriteUInt32((nint)(ObjectArrayAddr + 4), (uint)realPersistentLevelAddr);
    }

    private static void WriteObject(FakeProcessMemory memory, nint address, int nameIndex, nint classAddr, nint outerAddr)
    {
        memory.WriteUInt32(address + 40, (uint)outerAddr);
        memory.WriteInt32(address + 44, nameIndex);
        memory.WriteUInt32(address + 52, (uint)classAddr);
    }
}
