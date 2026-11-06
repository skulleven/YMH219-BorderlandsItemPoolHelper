using System;
using BorderlandsItemPoolHelper.GameHook;

namespace BorderlandsItemPoolHelper.GameHook.Tests;

public sealed class FakeProcessMemory : IProcessMemory
{
    private readonly byte[] _memory;

    public FakeProcessMemory(nint mainModuleBase = 0x10000, int totalMemorySize = 0x80000, int mainModuleSize = 0x4000)
    {
        if (totalMemorySize <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(totalMemorySize), "Total memory size must be positive.");
        }

        if (mainModuleSize <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(mainModuleSize), "Main module size must be positive.");
        }

        if (mainModuleBase < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(mainModuleBase), "Main module base must be non-negative.");
        }

        MainModuleBase = mainModuleBase;
        MainModuleSize = mainModuleSize;
        _memory = new byte[totalMemorySize];
    }

    public bool IsAlive { get; set; } = true;

    public bool Disposed { get; private set; }

    public nint MainModuleBase { get; }

    public int MainModuleSize { get; }

    public void WriteBytes(nint address, ReadOnlySpan<byte> data)
    {
        EnsureWritable(address, data.Length);
        data.CopyTo(_memory.AsSpan((int)address, data.Length));
    }

    public void WriteUInt32(nint address, uint value)
    {
        Span<byte> buffer = stackalloc byte[4];
        BitConverter.TryWriteBytes(buffer, value);
        WriteBytes(address, buffer);
    }

    public void WriteInt32(nint address, int value)
    {
        Span<byte> buffer = stackalloc byte[4];
        BitConverter.TryWriteBytes(buffer, value);
        WriteBytes(address, buffer);
    }

    public void WriteAsciiZ(nint address, string value)
    {
        ArgumentNullException.ThrowIfNull(value);

        var bytes = System.Text.Encoding.ASCII.GetBytes(value);
        EnsureWritable(address, bytes.Length + 1);
        WriteBytes(address, bytes);
        _memory[(int)address + bytes.Length] = 0;
    }

    public bool TryRead(nint address, Span<byte> buffer)
    {
        if (Disposed || !IsAlive)
        {
            return false;
        }

        if (address <= 0)
        {
            return false;
        }

        if ((long)address + buffer.Length > _memory.Length)
        {
            return false;
        }

        _memory.AsSpan((int)address, buffer.Length).CopyTo(buffer);
        return true;
    }

    public void Dispose()
    {
        Disposed = true;
    }

    private void EnsureWritable(nint address, int length)
    {
        ObjectDisposedException.ThrowIf(Disposed, this);

        if (!IsAlive)
        {
            throw new InvalidOperationException("Process is not alive.");
        }

        if (address <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(address), "Address must be positive.");
        }

        if (length < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(length), "Length must be non-negative.");
        }

        if ((long)address + length > _memory.Length)
        {
            throw new ArgumentOutOfRangeException(nameof(address), "Write exceeds memory bounds.");
        }
    }
}

