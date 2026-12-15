using System.Buffers.Binary;
using System.Text;
using Microsoft.Extensions.Logging;

namespace BorderlandsItemPoolHelper.GameHook;

#pragma warning disable CA1848
public sealed class Ue3ObjectWalker
{
    public const int MaxTArrayCount = 2_000_000;
    public const int MaxNameLength = 1024;
    public const int MaxOuterDepth = 8;

    private const int ChunkSize = 256;
    private const int PointerSize = 4;

    private readonly IProcessMemory _memory;
    private readonly GameHookOptions _options;
    private readonly ILogger<Ue3ObjectWalker>? _logger;

    public Ue3ObjectWalker(IProcessMemory memory, GameHookOptions options)
        : this(memory, options, null)
    {
    }

    public Ue3ObjectWalker(IProcessMemory memory, GameHookOptions options, ILogger<Ue3ObjectWalker>? logger)
    {
        ArgumentNullException.ThrowIfNull(memory);
        ArgumentNullException.ThrowIfNull(options);

        _memory = memory;
        _options = options;
        _logger = logger;

        byte[] moduleBytes = new byte[memory.MainModuleSize];
        if (!memory.TryRead(memory.MainModuleBase, moduleBytes))
        {
            throw new InvalidOperationException("Failed to read main module memory.");
        }

        GObjectsAddress = ResolvePointer(moduleBytes, options.Signatures.GObjects, "GObjects");
        GNamesAddress = ResolvePointer(moduleBytes, options.Signatures.GNames, "GNames");

        _logger?.LogInformation(
            "Resolved GObjects=0x{GObjects:X} GNames=0x{GNames:X}",
            GObjectsAddress,
            GNamesAddress);
    }

    public nint GObjectsAddress { get; }

    public nint GNamesAddress { get; }

    private nint ResolvePointer(byte[] moduleBytes, string signature, string name)
    {
        if (string.IsNullOrWhiteSpace(signature))
        {
            throw new ArgumentException($"Signature '{name}' must not be null or empty.", nameof(signature));
        }

        long? matchOffset = PatternScanner.Find(moduleBytes, signature);
        if (matchOffset is null)
        {
            throw new InvalidOperationException($"Signature '{name}' not found in main module.");
        }

        int dispOffset = _options.Signatures.PointerDispOffset;
        long operandOffset = matchOffset.Value + dispOffset;
        if (operandOffset < 0 || operandOffset + PointerSize > moduleBytes.Length)
        {
            throw new InvalidOperationException(
                $"Signature '{name}' pointer operand at offset {operandOffset} is outside module bounds.");
        }

        uint rawPtr = BinaryPrimitives.ReadUInt32LittleEndian(moduleBytes.AsSpan((int)operandOffset, PointerSize));
        return (nint)rawPtr;
    }

    private bool TryReadTArray(nint tarrayAddress, out nint dataPtr, out int count)
    {
        dataPtr = 0;
        count = 0;

        if (tarrayAddress == 0)
        {
            return false;
        }

        byte[] buffer = new byte[8];
        if (!_memory.TryRead(tarrayAddress, buffer))
        {
            return false;
        }

        uint rawDataPtr = BinaryPrimitives.ReadUInt32LittleEndian(buffer.AsSpan(0, 4));
        int rawCount = BinaryPrimitives.ReadInt32LittleEndian(buffer.AsSpan(4, 4));

        if (rawDataPtr == 0 || rawCount <= 0 || rawCount > MaxTArrayCount)
        {
            return false;
        }

        dataPtr = (nint)rawDataPtr;
        count = rawCount;
        return true;
    }

    public string? ReadName(int fnameIndex)
    {
        if (fnameIndex < 0)
        {
            return null;
        }

        if (!TryReadTArray(GNamesAddress, out nint dataPtr, out int count))
        {
            return null;
        }

        if (fnameIndex >= count)
        {
            return null;
        }

        byte[] entryBuffer = new byte[PointerSize];
        nint entrySlot = dataPtr + (nint)(fnameIndex * PointerSize);
        if (!_memory.TryRead(entrySlot, entryBuffer))
        {
            return null;
        }

        uint rawEntryPtr = BinaryPrimitives.ReadUInt32LittleEndian(entryBuffer);
        if (rawEntryPtr == 0)
        {
            return null;
        }

        nint nameAddress = (nint)rawEntryPtr + _options.FNameEntry.AnsiName;
        byte[] nameBuffer = new byte[MaxNameLength];
        int totalRead = 0;

        while (totalRead < MaxNameLength)
        {
            int toRead = Math.Min(ChunkSize, MaxNameLength - totalRead);
            if (!_memory.TryRead(nameAddress + totalRead, nameBuffer.AsSpan(totalRead, toRead)))
            {
                return null;
            }

            int nullIndex = Array.IndexOf(nameBuffer, (byte)0, totalRead, toRead);
            if (nullIndex >= 0)
            {
                return Encoding.ASCII.GetString(nameBuffer, 0, nullIndex);
            }

            totalRead += toRead;
        }

        return null;
    }

    public IReadOnlyList<nint> EnumerateObjects()
    {
        if (!TryReadTArray(GObjectsAddress, out nint dataPtr, out int count))
        {
            return Array.Empty<nint>();
        }

        long byteCount = (long)count * PointerSize;
        if (byteCount <= 0 || byteCount > int.MaxValue)
        {
            return Array.Empty<nint>();
        }

        byte[] buffer = new byte[(int)byteCount];
        if (!_memory.TryRead(dataPtr, buffer))
        {
            return Array.Empty<nint>();
        }

        List<nint> objects = new(count);
        for (int i = 0; i < count; i++)
        {
            uint rawPtr = BinaryPrimitives.ReadUInt32LittleEndian(buffer.AsSpan(i * PointerSize, PointerSize));
            if (rawPtr != 0)
            {
                objects.Add((nint)rawPtr);
            }
        }

        return objects;
    }

    public string? FindPersistentMapCode()
    {
        IReadOnlyList<nint> objects = EnumerateObjects();
        for (int i = objects.Count - 1; i >= 0; i--)
        {
            string? outerName = TryGetPersistentMapOuter(objects[i]);
            if (outerName is not null)
            {
                _logger?.LogDebug("Found persistent map code '{MapCode}' at GObjects[{Index}].", outerName, i);
                return outerName;
            }
        }

        return null;
    }

    private string? TryGetPersistentMapOuter(nint objPtr)
    {
        if (!TryReadInt32(objPtr + _options.UObject.Name, out int nameIndex))
        {
            return null;
        }

        if (!string.Equals(ReadName(nameIndex), "PersistentLevel", StringComparison.Ordinal))
        {
            return null;
        }

        if (!TryReadUInt32(objPtr + _options.UObject.Class, out uint classPtr) || classPtr == 0)
        {
            return null;
        }

        if (!TryReadInt32((nint)classPtr + _options.UObject.Name, out int classNameIndex))
        {
            return null;
        }

        if (!string.Equals(ReadName(classNameIndex), "Level", StringComparison.Ordinal))
        {
            return null;
        }

        string? outerName = ResolveOutermostName(objPtr);
        if (outerName is null)
        {
            return null;
        }

        if (!outerName.EndsWith("_P", StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        if (IsExcludedMap(outerName))
        {
            return null;
        }

        return outerName;
    }

    private string? ResolveOutermostName(nint objPtr)
    {
        if (objPtr == 0)
        {
            return null;
        }

        nint current = objPtr;
        string? lastName = null;

        for (int depth = 0; depth < MaxOuterDepth; depth++)
        {
            if (!TryReadUInt32(current + _options.UObject.Outer, out uint outerPtr) || outerPtr == 0)
            {
                return lastName;
            }

            if ((nint)outerPtr == current)
            {
                return null;
            }

            if (!TryReadInt32((nint)outerPtr + _options.UObject.Name, out int outerNameIndex))
            {
                return null;
            }

            string? name = ReadName(outerNameIndex);
            if (string.IsNullOrEmpty(name))
            {
                return null;
            }

            lastName = name;
            current = (nint)outerPtr;
        }

        _logger?.LogDebug("Outer chain exceeded MaxOuterDepth for object 0x{ObjPtr:X}.", objPtr);
        return null;
    }

    private static bool IsExcludedMap(string outerName)
    {
        return string.Equals(outerName, "MenuMap_P", StringComparison.OrdinalIgnoreCase)
            || string.Equals(outerName, "MenuMap", StringComparison.OrdinalIgnoreCase)
            || string.Equals(outerName, "Loader_P", StringComparison.OrdinalIgnoreCase)
            || string.Equals(outerName, "Loader", StringComparison.OrdinalIgnoreCase);
    }

    private bool TryReadInt32(nint address, out int value)
    {
        value = 0;
        byte[] buffer = new byte[4];
        if (!_memory.TryRead(address, buffer))
        {
            return false;
        }

        value = BinaryPrimitives.ReadInt32LittleEndian(buffer);
        return true;
    }

    private bool TryReadUInt32(nint address, out uint value)
    {
        value = 0;
        byte[] buffer = new byte[4];
        if (!_memory.TryRead(address, buffer))
        {
            return false;
        }

        value = BinaryPrimitives.ReadUInt32LittleEndian(buffer);
        return true;
    }
}
#pragma warning restore CA1848

