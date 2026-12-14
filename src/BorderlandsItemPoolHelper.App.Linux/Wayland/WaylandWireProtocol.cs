using System;
using System.Buffers.Binary;
using System.Runtime.InteropServices;
using System.Text;

namespace BorderlandsItemPoolHelper.App.Linux.Wayland;

public sealed class WaylandMessageWriter
{
    private byte[] _buffer;
    private int _length;

    public WaylandMessageWriter(int initialCapacity = 256)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(initialCapacity);
        _buffer = new byte[initialCapacity];
        _length = 0;
    }

    public int Length => _length;

    public void WriteUInt(uint value)
    {
        EnsureCapacity(4);
        BinaryPrimitives.WriteUInt32LittleEndian(_buffer.AsSpan(_length, 4), value);
        _length += 4;
    }

    public void WriteInt(int value) => WriteUInt(unchecked((uint)value));

    public void WriteString(string value)
    {
        ArgumentNullException.ThrowIfNull(value);
        int byteCount = Encoding.UTF8.GetByteCount(value);
        int padded = (byteCount + 1 + 3) & ~3;
        EnsureCapacity(4 + padded);
        BinaryPrimitives.WriteUInt32LittleEndian(_buffer.AsSpan(_length, 4), (uint)(byteCount + 1));
        _length += 4;
        Encoding.UTF8.GetBytes(value, _buffer.AsSpan(_length, byteCount));
        _length += byteCount;
        _buffer[_length++] = 0;
        int pad = padded - (byteCount + 1);
        if (pad > 0)
        {
            _buffer.AsSpan(_length, pad).Clear();
            _length += pad;
        }
    }

    public byte[] Build(uint objectId, ushort opcode)
    {
        int total = _length + 8;
        byte[] packet = new byte[total];
        BinaryPrimitives.WriteUInt32LittleEndian(packet.AsSpan(0, 4), objectId);
        uint sizeAndOpcode = (checked((uint)total) << 16) | opcode;
        BinaryPrimitives.WriteUInt32LittleEndian(packet.AsSpan(4, 4), sizeAndOpcode);
        if (_length > 0)
        {
            _buffer.AsSpan(0, _length).CopyTo(packet.AsSpan(8));
        }

        Reset();
        return packet;
    }

    public void Reset() => _length = 0;

    private void EnsureCapacity(int needed)
    {
        int required = _length + needed;
        if (required <= _buffer.Length)
        {
            return;
        }

        int newSize = _buffer.Length * 2;
        while (newSize < required)
        {
            newSize *= 2;
        }

        Array.Resize(ref _buffer, newSize);
    }
}

public readonly record struct WaylandIncomingMessage(uint ObjectId, ushort Opcode, byte[] Payload);

public static class WaylandMessageReader
{
    public static bool TryReadMessage(ReadOnlySpan<byte> buffer, out WaylandIncomingMessage message, out int bytesConsumed)
    {
        message = default;
        bytesConsumed = 0;
        if (buffer.Length < 8)
        {
            return false;
        }

        uint objectId = BinaryPrimitives.ReadUInt32LittleEndian(buffer[..4]);
        uint sizeAndOpcode = BinaryPrimitives.ReadUInt32LittleEndian(buffer.Slice(4, 4));
        int size = (int)(sizeAndOpcode >> 16);
        ushort opcode = (ushort)(sizeAndOpcode & 0xFFFFu);
        if (size < 8)
        {
            throw new InvalidOperationException($"Wayland message has invalid size {size}.");
        }

        if (buffer.Length < size)
        {
            return false;
        }

        byte[] payload = size > 8 ? buffer.Slice(8, size - 8).ToArray() : Array.Empty<byte>();
        message = new WaylandIncomingMessage(objectId, opcode, payload);
        bytesConsumed = size;
        return true;
    }

    public static uint ReadUInt(ReadOnlySpan<byte> payload, ref int offset)
    {
        if ((uint)offset + 4 > (uint)payload.Length)
        {
            throw new ArgumentOutOfRangeException(nameof(offset));
        }

        uint value = BinaryPrimitives.ReadUInt32LittleEndian(payload.Slice(offset, 4));
        offset += 4;
        return value;
    }

    public static int ReadInt(ReadOnlySpan<byte> payload, ref int offset)
        => unchecked((int)ReadUInt(payload, ref offset));

    public static string ReadString(ReadOnlySpan<byte> payload, ref int offset)
    {
        uint rawLen = ReadUInt(payload, ref offset);
        if (rawLen == 0)
        {
            return string.Empty;
        }

        if (rawLen > int.MaxValue - 3)
        {
            throw new ArgumentOutOfRangeException(nameof(payload));
        }

        int len = (int)rawLen;
        int padded = (len + 3) & ~3;
        if ((long)offset + padded > payload.Length)
        {
            throw new ArgumentOutOfRangeException(nameof(offset));
        }

        ReadOnlySpan<byte> str = payload.Slice(offset, len);
        string result = str.Length > 0 && str[^1] == 0
            ? Encoding.UTF8.GetString(str[..^1])
            : Encoding.UTF8.GetString(str);
        offset += padded;
        return result;
    }
}

[StructLayout(LayoutKind.Sequential)]
internal unsafe struct Iovec
{
    public void* IovBase;
    public nuint IovLen;
}

[StructLayout(LayoutKind.Sequential)]
internal unsafe struct MsgHdr
{
    public void* MsgName;
    public uint MsgNamelen;
    public uint Padding0;
    public Iovec* MsgIov;
    public nuint MsgIovlen;
    public void* MsgControl;
    public nuint MsgControllen;
    public int MsgFlags;
    public int Padding1;
}

[StructLayout(LayoutKind.Sequential)]
internal struct CmsgHdr
{
    public nuint CmsgLen;
    public int CmsgLevel;
    public int CmsgType;
}

[StructLayout(LayoutKind.Sequential)]
internal struct PollFd
{
    public int Fd;
    public short Events;
    public short Revents;
}

internal static partial class LinuxWaylandNative
{
    public const int AF_UNIX = 1;
    public const int SOCK_STREAM = 1;
    public const int SOCK_CLOEXEC = 0x80000;
    public const int MSG_NOSIGNAL = 0x4000;
    public const int MSG_DONTWAIT = 0x40;
    public const int SOL_SOCKET = 1;
    public const int SCM_RIGHTS = 1;
    public const int POLLIN = 0x0001;
    public const uint MFD_CLOEXEC = 1;
    public const int PROT_READ = 1;
    public const int PROT_WRITE = 2;
    public const int MAP_SHARED = 1;
    public static readonly nint MAP_FAILED = -1;

    [LibraryImport("libc", SetLastError = true)]
    public static partial int socket(int domain, int type, int protocol);

    [LibraryImport("libc", SetLastError = true)]
    public static unsafe partial int connect(int sockfd, byte* addr, uint addrlen);

    [LibraryImport("libc", SetLastError = true)]
    public static unsafe partial nint sendmsg(int sockfd, MsgHdr* msg, int flags);

    [LibraryImport("libc", SetLastError = true)]
    public static unsafe partial nint recv(int sockfd, byte* buf, nuint len, int flags);

    [LibraryImport("libc", SetLastError = true)]
    public static unsafe partial int poll(PollFd* fds, nuint nfds, int timeout);

    [LibraryImport("libc", SetLastError = true)]
    public static unsafe partial int memfd_create(byte* name, uint flags);

    [LibraryImport("libc", SetLastError = true)]
    public static partial int ftruncate(int fd, long length);

    [LibraryImport("libc", SetLastError = true)]
    public static partial nint mmap(nint addr, nuint length, int prot, int flags, int fd, long offset);

    [LibraryImport("libc", SetLastError = true)]
    public static partial int munmap(nint addr, nuint length);

    [LibraryImport("libc", SetLastError = true)]
    public static partial int close(int fd);

    public static unsafe bool SendPacket(int sockfd, ReadOnlySpan<byte> data, int? attachedFd)
    {
        if (data.IsEmpty)
        {
            return true;
        }

        fixed (byte* dataPtr = data)
        {
            Iovec iov = new()
            {
                IovBase = dataPtr,
                IovLen = (nuint)data.Length,
            };

            MsgHdr hdr = default;
            hdr.MsgIov = &iov;
            hdr.MsgIovlen = 1;

            byte* controlBuffer = stackalloc byte[32];
            if (attachedFd.HasValue)
            {
                new Span<byte>(controlBuffer, 32).Clear();
                CmsgHdr* cmsg = (CmsgHdr*)controlBuffer;
                nuint cmsgLen = (nuint)sizeof(CmsgHdr) + sizeof(int);
                nuint align = (nuint)sizeof(nuint);
                nuint cmsgSpace = (cmsgLen + align - 1) & ~(align - 1);
                cmsg->CmsgLen = cmsgLen;
                cmsg->CmsgLevel = SOL_SOCKET;
                cmsg->CmsgType = SCM_RIGHTS;
                int* fdSlot = (int*)(controlBuffer + sizeof(CmsgHdr));
                *fdSlot = attachedFd.Value;
                hdr.MsgControl = controlBuffer;
                hdr.MsgControllen = cmsgSpace;
            }

            nint result = sendmsg(sockfd, &hdr, MSG_NOSIGNAL);
            return result == data.Length;
        }
    }
}

