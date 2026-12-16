using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using Microsoft.Extensions.Logging;

namespace BorderlandsItemPoolHelper.App.Linux.Wayland;

public enum OverlayCorner
{
    TopRight,
    TopLeft,
    BottomRight,
    BottomLeft,
}

public sealed class WaylandLayerShellSurface : IDisposable
{
    private const uint DisplayId = 1;
    private const uint SeatCapabilityPointer = 1;

    private const uint AnchorTop = 1;
    private const uint AnchorBottom = 2;
    private const uint AnchorLeft = 4;
    private const uint AnchorRight = 8;
    private const uint LayerOverlay = 3;
    private const uint FormatArgb8888 = 0;
    private const uint BtnLeft = 272;
    private const uint ButtonStateReleased = 0;
    private const uint ButtonStatePressed = 1;

    private readonly ILogger _logger;
    private readonly object _sync = new();
    private readonly byte[] _receiveBuffer = new byte[65536];
    private readonly uint[] _bufferIds = new uint[2];

    private string _socketPath;
    private int _receiveCount;
    private int _socketFd = -1;
    private int _shmFd = -1;
    private nint _shmMap = nint.Zero;
    private nuint _shmMapLength;
    private int _frameBytes;
    private int _activeSlot;
    private byte[]? _lastFrame;

    private uint _nextId = 2;
    private uint _registryId;
    private uint _callbackId;
    private uint _compositorId;
    private uint _shmId;
    private uint _layerShellId;
    private uint _surfaceId;
    private uint _layerSurfaceId;
    private uint _seatId;
    private uint _pointerId;
    private int _width;
    private int _height;
    private OverlayCorner _corner;
    private int _margin;
    private bool _clickThrough;
    private bool _visible = true;
    private bool _connectionLost;
    private bool _disposed;
    private bool _useFreePosition;
    private int _freeMarginLeft;
    private int _freeMarginTop;
    private int _pointerX;
    private int _pointerY;
    private bool _isDragging;
    private int _dragAnchorX;
    private int _dragAnchorY;
    private Thread? _eventThread;

    private WaylandLayerShellSurface(
        ILogger logger,
        string socketPath,
        int socketFd,
        int width,
        int height,
        OverlayCorner corner,
        int margin,
        bool clickThrough)
    {
        _logger = logger;
        _socketPath = socketPath;
        _socketFd = socketFd;
        _width = width;
        _height = height;
        _corner = corner;
        _margin = margin;
        _clickThrough = clickThrough;
    }

    public int Width
    {
        get { lock (_sync) { return _width; } }
    }

    public int Height
    {
        get { lock (_sync) { return _height; } }
    }

    public OverlayCorner Corner
    {
        get { lock (_sync) { return _corner; } }
    }

    public bool IsClickThrough
    {
        get { lock (_sync) { return _clickThrough; } }
    }

    public bool IsVisible
    {
        get { lock (_sync) { return _visible; } }
    }

    public static string? ResolveWaylandSocketPath()
    {
        string? waylandDisplay = Environment.GetEnvironmentVariable("WAYLAND_DISPLAY");
        if (string.IsNullOrEmpty(waylandDisplay))
        {
            return null;
        }

        if (Path.IsPathRooted(waylandDisplay))
        {
            return waylandDisplay;
        }

        string? runtimeDir = Environment.GetEnvironmentVariable("XDG_RUNTIME_DIR");
        if (string.IsNullOrEmpty(runtimeDir))
        {
            return null;
        }

        return Path.Combine(runtimeDir, waylandDisplay);
    }

    public static uint GetAnchorMask(OverlayCorner corner) => corner switch
    {
        OverlayCorner.TopRight => AnchorTop | AnchorRight,
        OverlayCorner.TopLeft => AnchorTop | AnchorLeft,
        OverlayCorner.BottomRight => AnchorBottom | AnchorRight,
        OverlayCorner.BottomLeft => AnchorBottom | AnchorLeft,
        _ => throw new ArgumentOutOfRangeException(nameof(corner)),
    };

    public static int FixedToInt(int wlFixed) => wlFixed >> 8;

    public static bool HasPointerCapability(uint seatCapabilities) => (seatCapabilities & SeatCapabilityPointer) != 0;

    public static (int Left, int Top) ApplyDragDelta(int currentLeft, int currentTop, int dx, int dy) =>
        (Math.Max(0, currentLeft + dx), Math.Max(0, currentTop + dy));

    public static WaylandLayerShellSurface? TryCreate(
        int width,
        int height,
        OverlayCorner corner,
        int margin,
        bool clickThrough,
        ILogger logger)
    {
        ArgumentNullException.ThrowIfNull(logger);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(width);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(height);
        ArgumentOutOfRangeException.ThrowIfNegative(margin);

        if (!OperatingSystem.IsLinux())
        {
            return null;
        }

        string? socketPath = ResolveWaylandSocketPath();
        if (socketPath is null || !Path.Exists(socketPath))
        {
#pragma warning disable CA1848
            logger.LogInformation("Wayland: socket unavailable ('{Path}'); falling back to X11 overlay.", socketPath ?? "<unset>");
#pragma warning restore CA1848
            return null;
        }

        int fd = ConnectUnixSocket(socketPath);
        if (fd < 0)
        {
#pragma warning disable CA1848
            logger.LogWarning("Wayland: failed to connect to '{Path}' (errno={Errno}).", socketPath, Marshal.GetLastPInvokeError());
#pragma warning restore CA1848
            return null;
        }

        WaylandLayerShellSurface? surface = null;
        try
        {
            surface = new WaylandLayerShellSurface(logger, socketPath, fd, width, height, corner, margin, clickThrough);
            if (!surface.InitializeLocked())
            {
                surface.Dispose();
                return null;
            }

            surface.StartEventLoop();

#pragma warning disable CA1848
            logger.LogInformation(
                "Wayland: zwlr_layer_shell_v1 LAYER_OVERLAY initialized ({Width}x{Height}, corner={Corner}, seat={Seat}, pointer={Pointer}).",
                width,
                height,
                corner,
                surface._seatId != 0,
                surface._pointerId != 0);
#pragma warning restore CA1848
            return surface;
        }
        catch (Exception ex)
        {
#pragma warning disable CA1848
            logger.LogWarning(ex, "Wayland: layer-shell initialization failed; falling back to X11 overlay.");
#pragma warning restore CA1848
            if (surface is not null)
            {
                surface.Dispose();
            }
            else
            {
                _ = LinuxWaylandNative.close(fd);
            }

            return null;
        }
    }

    public void SetClickThrough(bool enabled)
    {
        lock (_sync)
        {
            if (_disposed || _clickThrough == enabled)
            {
                return;
            }

            _clickThrough = enabled;
            if (enabled)
            {
                _isDragging = false;
            }

#pragma warning disable CA1848
            _logger.LogInformation("Wayland: SetClickThrough({Enabled}) (seat={HasSeat}, pointer={HasPointer}).", enabled, _seatId != 0, _pointerId != 0);
#pragma warning restore CA1848

            if (!_visible)
            {
                return;
            }

            ExecuteWithReconnectLocked(() =>
            {
                ApplyInputRegionLocked(_clickThrough);
                CommitSurfaceLocked();
            });
        }
    }

    public void SetCorner(OverlayCorner corner, int margin)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(margin);
        lock (_sync)
        {
            if (_disposed)
            {
                return;
            }

            _corner = corner;
            _margin = margin;
            _useFreePosition = false;
            _isDragging = false;
            ExecuteWithReconnectLocked(() =>
            {
                ApplyAnchorAndMarginsLocked();
                CommitSurfaceLocked();
            });
        }
    }

    public void SetVisible(bool visible)
    {
        lock (_sync)
        {
            if (_disposed || _visible == visible)
            {
                return;
            }

            _visible = visible;
            ExecuteWithReconnectLocked(() =>
            {
                if (!visible)
                {
                    ApplyInputRegionLocked(clickThrough: true);
                    PresentZeroFrameLocked();
                }
                else
                {
                    ApplyInputRegionLocked(_clickThrough);
                    if (_lastFrame is not null && _lastFrame.Length == _frameBytes)
                    {
                        PresentPixelsLocked(_lastFrame);
                    }
                    else
                    {
                        CommitSurfaceLocked();
                    }
                }
            });
        }
    }

    public bool PresentBgraFrame(ReadOnlySpan<byte> bgraPixels, int width, int height)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(width);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(height);
        int byteCount = checked(width * height * 4);
        if (bgraPixels.Length < byteCount)
        {
            throw new ArgumentException("Pixel buffer too small for specified dimensions.", nameof(bgraPixels));
        }

        byte[] copy = bgraPixels[..byteCount].ToArray();

        lock (_sync)
        {
            if (_disposed)
            {
                return false;
            }

            _lastFrame = copy;
            if (!_visible)
            {
                return true;
            }

            try
            {
                ExecuteWithReconnectLocked(() =>
                {
                    if (width != _width || height != _height || _bufferIds[0] == 0)
                    {
                        _width = width;
                        _height = height;
                        PrimePersistentBuffersLocked(width, height);
                    }

                    PresentPixelsLocked(copy);
                });
                return true;
            }
            catch (IOException ex)
            {
#pragma warning disable CA1848
                _logger.LogWarning(ex, "Wayland layer-shell frame presentation failed after reconnect.");
#pragma warning restore CA1848
                return false;
            }
        }
    }

    public void Dispose()
    {
        Thread? eventThread;
        lock (_sync)
        {
            if (_disposed)
            {
                return;
            }

            Volatile.Write(ref _disposed, true);
            eventThread = _eventThread;
            _eventThread = null;
            CloseConnectionLocked();
        }

        if (eventThread is not null && !ReferenceEquals(Thread.CurrentThread, eventThread))
        {
            eventThread.Join(200);
        }
    }

    private void ExecuteWithReconnectLocked(Action action)
    {
        for (int attempt = 0; attempt < 2; attempt++)
        {
            if (_connectionLost || _socketFd < 0)
            {
                if (!ReconnectLocked())
                {
                    throw new IOException("Wayland: failed to reconnect to compositor.");
                }
            }

            try
            {
                DrainIncomingEventsLocked();
                if (_connectionLost)
                {
                    throw new IOException("Wayland: compositor closed layer surface.");
                }

                action();
                return;
            }
            catch (IOException) when (attempt == 0)
            {
                _connectionLost = true;
            }
        }
    }

    private bool ReconnectLocked()
    {
        CloseConnectionLocked();

        string? path = ResolveWaylandSocketPath() ?? _socketPath;
        if (string.IsNullOrEmpty(path) || !Path.Exists(path))
        {
            return false;
        }

        int fd = ConnectUnixSocket(path);
        if (fd < 0)
        {
            return false;
        }

        _socketPath = path;
        _socketFd = fd;
        _receiveCount = 0;
        _nextId = 2;
        _connectionLost = false;

        if (!InitializeLocked())
        {
            CloseConnectionLocked();
            return false;
        }

#pragma warning disable CA1848
        _logger.LogInformation("Wayland: reconnected zwlr_layer_shell_v1 LAYER_OVERLAY cleanly.");
#pragma warning restore CA1848
        return true;
    }

    private void CloseConnectionLocked()
    {
        _bufferIds[0] = 0;
        _bufferIds[1] = 0;
        _frameBytes = 0;
        _activeSlot = 0;
        _registryId = 0;
        _callbackId = 0;
        _compositorId = 0;
        _shmId = 0;
        _layerShellId = 0;
        _surfaceId = 0;
        _layerSurfaceId = 0;
        _seatId = 0;
        _pointerId = 0;
        _isDragging = false;

        if (_shmMap != nint.Zero)
        {
            _ = LinuxWaylandNative.munmap(_shmMap, _shmMapLength);
            _shmMap = nint.Zero;
            _shmMapLength = 0;
        }

        if (_shmFd >= 0)
        {
            _ = LinuxWaylandNative.close(_shmFd);
            _shmFd = -1;
        }

        if (_socketFd >= 0)
        {
            _ = LinuxWaylandNative.close(_socketFd);
            _socketFd = -1;
        }
    }

    private static unsafe int ConnectUnixSocket(string socketPath)
    {
        byte[] pathBytes = Encoding.UTF8.GetBytes(socketPath);
        if (pathBytes.Length >= 108)
        {
            return -1;
        }

        int fd = LinuxWaylandNative.socket(
            LinuxWaylandNative.AF_UNIX,
            LinuxWaylandNative.SOCK_STREAM | LinuxWaylandNative.SOCK_CLOEXEC,
            0);
        if (fd < 0)
        {
            return -1;
        }

        byte* addr = stackalloc byte[110];
        new Span<byte>(addr, 110).Clear();
        *(ushort*)addr = (ushort)LinuxWaylandNative.AF_UNIX;
        pathBytes.CopyTo(new Span<byte>(addr + 2, 108));

        int result = LinuxWaylandNative.connect(fd, addr, (uint)(2 + pathBytes.Length + 1));
        if (result != 0)
        {
            _ = LinuxWaylandNative.close(fd);
            return -1;
        }

        return fd;
    }

    private bool InitializeLocked()
    {
        _nextId = 2;
        _registryId = AllocateIdLocked();
        _callbackId = AllocateIdLocked();

        var writer = new WaylandMessageWriter();
        writer.WriteUInt(_registryId);
        SendLocked(writer.Build(DisplayId, 1), null);

        writer.WriteUInt(_callbackId);
        SendLocked(writer.Build(DisplayId, 0), null);

        uint compositorName = 0, compositorVer = 0;
        uint shmName = 0, shmVer = 0;
        uint layerShellName = 0, layerShellVer = 0;
        uint seatName = 0, seatVer = 0;
        bool sawCompositor = false, sawShm = false, sawLayerShell = false, sawSeat = false;

        long deadline = Environment.TickCount64 + 2000;
        while (true)
        {
            long remaining = deadline - Environment.TickCount64;
            if (remaining <= 0)
            {
#pragma warning disable CA1848
                _logger.LogWarning("Wayland: registry sync timed out.");
#pragma warning restore CA1848
                return false;
            }

            if (!WaitReadable((int)Math.Min(remaining, 250)) || !ReadMoreLocked())
            {
                continue;
            }

            while (TryDequeueMessageLocked(out WaylandIncomingMessage msg))
            {
                if (HandleCommonEventLocked(msg))
                {
                    if (_connectionLost)
                    {
                        return false;
                    }

                    continue;
                }

                if (msg.ObjectId == _registryId && msg.Opcode == 0)
                {
                    int offset = 0;
                    uint name = WaylandMessageReader.ReadUInt(msg.Payload, ref offset);
                    string iface = WaylandMessageReader.ReadString(msg.Payload, ref offset);
                    uint version = WaylandMessageReader.ReadUInt(msg.Payload, ref offset);
                    if (iface == "wl_compositor")
                    {
                        sawCompositor = true;
                        compositorName = name;
                        compositorVer = version;
                    }
                    else if (iface == "wl_shm")
                    {
                        sawShm = true;
                        shmName = name;
                        shmVer = version;
                    }
                    else if (iface == "zwlr_layer_shell_v1")
                    {
                        sawLayerShell = true;
                        layerShellName = name;
                        layerShellVer = version;
                    }
                    else if (iface == "wl_seat" && !sawSeat)
                    {
                        sawSeat = true;
                        seatName = name;
                        seatVer = version;
                    }
                }
                else if (msg.ObjectId == _callbackId && msg.Opcode == 0)
                {
                    if (!sawCompositor || !sawShm || !sawLayerShell)
                    {
#pragma warning disable CA1848
                        _logger.LogInformation(
                            "Wayland: missing required globals (compositor={C}, shm={S}, zwlr_layer_shell_v1={L}).",
                            sawCompositor,
                            sawShm,
                            sawLayerShell);
#pragma warning restore CA1848
                        return false;
                    }

                    return BindAndCreateLocked(
                        compositorName,
                        compositorVer,
                        shmName,
                        shmVer,
                        layerShellName,
                        layerShellVer,
                        sawSeat,
                        seatName,
                        seatVer);
                }
            }
        }
    }

    private bool BindAndCreateLocked(
        uint compositorName,
        uint compositorVer,
        uint shmName,
        uint shmVer,
        uint layerShellName,
        uint layerShellVer,
        bool sawSeat,
        uint seatName,
        uint seatVer)
    {
        var writer = new WaylandMessageWriter();

        // Allocate every Wayland client object ID strictly sequentially (no gaps)
        // in the exact order sent on the wire to satisfy libwayland-server's wl_map.
        _compositorId = AllocateIdLocked();
        BindGlobalLocked(writer, compositorName, "wl_compositor", Math.Min(compositorVer, 4u), _compositorId);

        _shmId = AllocateIdLocked();
        BindGlobalLocked(writer, shmName, "wl_shm", Math.Min(shmVer, 1u), _shmId);

        _layerShellId = AllocateIdLocked();
        BindGlobalLocked(writer, layerShellName, "zwlr_layer_shell_v1", Math.Min(layerShellVer, 4u), _layerShellId);

        _surfaceId = AllocateIdLocked();
        writer.WriteUInt(_surfaceId);
        SendLocked(writer.Build(_compositorId, 0), null);

        _layerSurfaceId = AllocateIdLocked();
        writer.WriteUInt(_layerSurfaceId);
        writer.WriteUInt(_surfaceId);
        writer.WriteUInt(0);
        writer.WriteUInt(LayerOverlay);
        writer.WriteString("borderlands-echo-overlay");
        SendLocked(writer.Build(_layerShellId, 0), null);

        if (sawSeat)
        {
            _seatId = AllocateIdLocked();
            BindGlobalLocked(writer, seatName, "wl_seat", Math.Min(seatVer, 5u), _seatId);
        }

        writer.WriteUInt((uint)_width);
        writer.WriteUInt((uint)_height);
        SendLocked(writer.Build(_layerSurfaceId, 0), null);

        ApplyAnchorAndMarginsLocked();

        writer.WriteInt(-1);
        SendLocked(writer.Build(_layerSurfaceId, 2), null);

        writer.WriteUInt(0);
        SendLocked(writer.Build(_layerSurfaceId, 4), null);

        ApplyInputRegionLocked(_clickThrough);
        CommitSurfaceLocked();

        if (!WaitForConfigureLocked())
        {
            return false;
        }

        PrimePersistentBuffersLocked(_width, _height);
        return true;
    }

    private unsafe void PrimePersistentBuffersLocked(int width, int height)
    {
        int frameBytes = checked(width * height * 4);
        int totalBytes = checked(frameBytes * 2);

        if (_bufferIds[0] != 0)
        {
            SendSingleOpcodeLocked(_bufferIds[0], 0);
            _bufferIds[0] = 0;
        }

        if (_bufferIds[1] != 0)
        {
            SendSingleOpcodeLocked(_bufferIds[1], 0);
            _bufferIds[1] = 0;
        }

        if (_shmMap != nint.Zero)
        {
            _ = LinuxWaylandNative.munmap(_shmMap, _shmMapLength);
            _shmMap = nint.Zero;
            _shmMapLength = 0;
        }

        if (_shmFd >= 0)
        {
            _ = LinuxWaylandNative.close(_shmFd);
            _shmFd = -1;
        }

        byte[] memfdName = "borderlands-echo-overlay\0"u8.ToArray();
        int fd;
        fixed (byte* namePtr = memfdName)
        {
            fd = LinuxWaylandNative.memfd_create(namePtr, LinuxWaylandNative.MFD_CLOEXEC);
        }

        if (fd < 0)
        {
            throw new IOException($"Wayland: memfd_create failed (errno={Marshal.GetLastPInvokeError()}).");
        }

        if (LinuxWaylandNative.ftruncate(fd, totalBytes) != 0)
        {
            _ = LinuxWaylandNative.close(fd);
            throw new IOException($"Wayland: ftruncate failed (errno={Marshal.GetLastPInvokeError()}).");
        }

        nint mapped = LinuxWaylandNative.mmap(
            nint.Zero,
            (nuint)totalBytes,
            LinuxWaylandNative.PROT_READ | LinuxWaylandNative.PROT_WRITE,
            LinuxWaylandNative.MAP_SHARED,
            fd,
            0);
        if (mapped == LinuxWaylandNative.MAP_FAILED)
        {
            _ = LinuxWaylandNative.close(fd);
            throw new IOException($"Wayland: mmap failed (errno={Marshal.GetLastPInvokeError()}).");
        }

        _shmFd = fd;
        _shmMap = mapped;
        _shmMapLength = (nuint)totalBytes;
        _frameBytes = frameBytes;
        _activeSlot = 0;

        uint poolId = AllocateIdLocked();
        _bufferIds[0] = AllocateIdLocked();
        _bufferIds[1] = AllocateIdLocked();

        var writer = new WaylandMessageWriter();
        writer.WriteUInt(poolId);
        writer.WriteInt(totalBytes);
        SendLocked(writer.Build(_shmId, 0), _shmFd);

        CreateShmBufferLocked(writer, poolId, _bufferIds[0], 0, width, height);
        CreateShmBufferLocked(writer, poolId, _bufferIds[1], frameBytes, width, height);

        // Per Wayland wl_shm_pool spec, buffers remain valid after destroying the pool.
        SendSingleOpcodeLocked(poolId, 1);
    }

    private void CreateShmBufferLocked(
        WaylandMessageWriter writer,
        uint poolId,
        uint bufferId,
        int offset,
        int width,
        int height)
    {
        writer.WriteUInt(bufferId);
        writer.WriteInt(offset);
        writer.WriteInt(width);
        writer.WriteInt(height);
        writer.WriteInt(width * 4);
        writer.WriteUInt(FormatArgb8888);
        SendLocked(writer.Build(poolId, 0), null);
    }

    private unsafe void PresentPixelsLocked(ReadOnlySpan<byte> bgra)
    {
        int nextSlot = 1 - _activeSlot;
        long offset = (long)nextSlot * _frameBytes;
        fixed (byte* srcPtr = bgra[.._frameBytes])
        {
            Buffer.MemoryCopy(srcPtr, (byte*)_shmMap + offset, _frameBytes, _frameBytes);
        }

        var writer = new WaylandMessageWriter();
        AttachAndDamageLocked(writer, _bufferIds[nextSlot], _width, _height);
        CommitSurfaceLocked();
        _activeSlot = nextSlot;
    }

    private unsafe void PresentZeroFrameLocked()
    {
        if (_shmMap == nint.Zero || _bufferIds[0] == 0)
        {
            return;
        }

        int nextSlot = 1 - _activeSlot;
        long offset = (long)nextSlot * _frameBytes;
        new Span<byte>((byte*)_shmMap + offset, _frameBytes).Clear();

        var writer = new WaylandMessageWriter();
        AttachAndDamageLocked(writer, _bufferIds[nextSlot], _width, _height);
        CommitSurfaceLocked();
        _activeSlot = nextSlot;
    }

    private void BindGlobalLocked(WaylandMessageWriter writer, uint name, string iface, uint version, uint newId)
    {
        writer.WriteUInt(name);
        writer.WriteString(iface);
        writer.WriteUInt(version);
        writer.WriteUInt(newId);
        SendLocked(writer.Build(_registryId, 0), null);
    }

    private void ApplyAnchorAndMarginsLocked()
    {
        var writer = new WaylandMessageWriter();
        if (_useFreePosition)
        {
            writer.WriteUInt(AnchorTop | AnchorLeft);
            SendLocked(writer.Build(_layerSurfaceId, 1), null);

            writer.WriteInt(_freeMarginTop);
            writer.WriteInt(0);
            writer.WriteInt(0);
            writer.WriteInt(_freeMarginLeft);
            SendLocked(writer.Build(_layerSurfaceId, 3), null);
            return;
        }

        writer.WriteUInt(GetAnchorMask(_corner));
        SendLocked(writer.Build(_layerSurfaceId, 1), null);

        (int top, int right, int bottom, int left) = _corner switch
        {
            OverlayCorner.TopRight => (_margin, _margin, 0, 0),
            OverlayCorner.TopLeft => (_margin, 0, 0, _margin),
            OverlayCorner.BottomRight => (0, _margin, _margin, 0),
            _ => (0, 0, _margin, _margin),
        };

        writer.WriteInt(top);
        writer.WriteInt(right);
        writer.WriteInt(bottom);
        writer.WriteInt(left);
        SendLocked(writer.Build(_layerSurfaceId, 3), null);
    }

    private void ApplyInputRegionLocked(bool clickThrough)
    {
        var writer = new WaylandMessageWriter();
        if (clickThrough)
        {
            uint regionId = AllocateIdLocked();
            writer.WriteUInt(regionId);
            SendLocked(writer.Build(_compositorId, 1), null);

            writer.WriteUInt(regionId);
            SendLocked(writer.Build(_surfaceId, 5), null);

            SendSingleOpcodeLocked(regionId, 0);
        }
        else
        {
            writer.WriteUInt(0);
            SendLocked(writer.Build(_surfaceId, 5), null);
        }
    }

    private bool WaitForConfigureLocked()
    {
        long deadline = Environment.TickCount64 + 2000;
        while (true)
        {
            long remaining = deadline - Environment.TickCount64;
            if (remaining <= 0)
            {
#pragma warning disable CA1848
                _logger.LogWarning("Wayland: zwlr_layer_surface_v1.configure timed out.");
#pragma warning restore CA1848
                return false;
            }

            if (!WaitReadable((int)Math.Min(remaining, 250)) || !ReadMoreLocked())
            {
                continue;
            }

            while (TryDequeueMessageLocked(out WaylandIncomingMessage msg))
            {
                if (HandleCommonEventLocked(msg))
                {
                    if (_connectionLost)
                    {
                        return false;
                    }

                    continue;
                }

                if (msg.ObjectId == _layerSurfaceId && msg.Opcode == 0)
                {
                    int offset = 0;
                    uint serial = WaylandMessageReader.ReadUInt(msg.Payload, ref offset);
                    AckConfigureLocked(serial);
                    return true;
                }
            }
        }
    }

    private void DrainIncomingEventsLocked()
    {
        while (WaitReadable(0) && ReadMoreLocked())
        {
            while (TryDequeueMessageLocked(out WaylandIncomingMessage msg))
            {
                if (HandleCommonEventLocked(msg))
                {
                    continue;
                }

                if (msg.ObjectId == _layerSurfaceId && msg.Opcode == 0)
                {
                    int offset = 0;
                    uint serial = WaylandMessageReader.ReadUInt(msg.Payload, ref offset);
                    AckConfigureLocked(serial);
                }
            }
        }
    }

    private bool HandleCommonEventLocked(WaylandIncomingMessage msg)
    {
        if (msg.ObjectId == DisplayId && msg.Opcode == 0)
        {
            int offset = 0;
            uint targetId = WaylandMessageReader.ReadUInt(msg.Payload, ref offset);
            uint code = WaylandMessageReader.ReadUInt(msg.Payload, ref offset);
            string message = WaylandMessageReader.ReadString(msg.Payload, ref offset);
#pragma warning disable CA1848
            _logger.LogError("Wayland compositor protocol error on object {Obj} (code {Code}): {Message}", targetId, code, message);
#pragma warning restore CA1848
            _connectionLost = true;
            return true;
        }

        if (msg.ObjectId == _layerSurfaceId && msg.Opcode == 1)
        {
#pragma warning disable CA1848
            _logger.LogInformation("Wayland: compositor closed zwlr_layer_surface_v1; will reconnect on next frame.");
#pragma warning restore CA1848
            _connectionLost = true;
            return true;
        }

        if (_seatId != 0 && msg.ObjectId == _seatId && msg.Opcode == 0)
        {
            if (msg.Payload.Length >= 4)
            {
                int offset = 0;
                uint capabilities = WaylandMessageReader.ReadUInt(msg.Payload, ref offset);
                if (HasPointerCapability(capabilities) && _pointerId == 0)
                {
                    _pointerId = AllocateIdLocked();
                    var writer = new WaylandMessageWriter();
                    writer.WriteUInt(_pointerId);
                    SendLocked(writer.Build(_seatId, 0), null);
#pragma warning disable CA1848
                    _logger.LogInformation(
                        "Wayland: bound wl_pointer (id={PointerId}) from wl_seat.capabilities=0x{Caps:X}.",
                        _pointerId,
                        capabilities);
#pragma warning restore CA1848
                }
            }

            return true;
        }

        if (_pointerId != 0 && msg.ObjectId == _pointerId)
        {
            HandlePointerEventLocked(msg);
            return true;
        }

        return false;
    }

    private void HandlePointerEventLocked(WaylandIncomingMessage msg)
    {
        int offset = 0;
        switch (msg.Opcode)
        {
            case 0: // wl_pointer.enter(serial, surface, surface_x, surface_y)
                if (msg.Payload.Length >= 16)
                {
                    _ = WaylandMessageReader.ReadUInt(msg.Payload, ref offset);
                    _ = WaylandMessageReader.ReadUInt(msg.Payload, ref offset);
                    _pointerX = FixedToInt(WaylandMessageReader.ReadInt(msg.Payload, ref offset));
                    _pointerY = FixedToInt(WaylandMessageReader.ReadInt(msg.Payload, ref offset));
                }

                break;

            case 1: // wl_pointer.leave(serial, surface)
                _isDragging = false;
                break;

            case 2: // wl_pointer.motion(time, surface_x, surface_y)
                if (msg.Payload.Length >= 12)
                {
                    _ = WaylandMessageReader.ReadUInt(msg.Payload, ref offset);
                    int x = FixedToInt(WaylandMessageReader.ReadInt(msg.Payload, ref offset));
                    int y = FixedToInt(WaylandMessageReader.ReadInt(msg.Payload, ref offset));
                    _pointerX = x;
                    _pointerY = y;

                    if (_isDragging && !_clickThrough && _visible)
                    {
                        int dx = x - _dragAnchorX;
                        int dy = y - _dragAnchorY;
                        if (dx != 0 || dy != 0)
                        {
                            (_freeMarginLeft, _freeMarginTop) = ApplyDragDelta(_freeMarginLeft, _freeMarginTop, dx, dy);
                            _useFreePosition = true;
                            ApplyAnchorAndMarginsLocked();
                            CommitSurfaceLocked();
                        }
                    }
                }

                break;

            case 3: // wl_pointer.button(serial, time, button, state)
                if (msg.Payload.Length >= 16)
                {
                    _ = WaylandMessageReader.ReadUInt(msg.Payload, ref offset);
                    _ = WaylandMessageReader.ReadUInt(msg.Payload, ref offset);
                    uint button = WaylandMessageReader.ReadUInt(msg.Payload, ref offset);
                    uint state = WaylandMessageReader.ReadUInt(msg.Payload, ref offset);
                    if (button == BtnLeft)
                    {
                        if (state == ButtonStatePressed && !_clickThrough && _visible)
                        {
                            if (!_useFreePosition)
                            {
                                _freeMarginLeft = _corner is OverlayCorner.TopLeft or OverlayCorner.BottomLeft
                                    ? _margin
                                    : 400;
                                _freeMarginTop = _corner is OverlayCorner.TopLeft or OverlayCorner.TopRight
                                    ? _margin
                                    : 200;
                            }

                            _isDragging = true;
                            _dragAnchorX = _pointerX;
                            _dragAnchorY = _pointerY;
#pragma warning disable CA1848
                            _logger.LogInformation(
                                "Wayland: overlay drag started at local=({X},{Y}), origin=({Left},{Top}).",
                                _pointerX,
                                _pointerY,
                                _freeMarginLeft,
                                _freeMarginTop);
#pragma warning restore CA1848
                        }
                        else if (state == ButtonStateReleased && _isDragging)
                        {
                            _isDragging = false;
#pragma warning disable CA1848
                            _logger.LogInformation(
                                "Wayland: overlay drag ended at margin=({Left},{Top}).",
                                _freeMarginLeft,
                                _freeMarginTop);
#pragma warning restore CA1848
                        }
                    }
                }

                break;
        }
    }

    private void StartEventLoop()
    {
        if (_seatId == 0)
        {
            return;
        }

        var thread = new Thread(RunEventLoop)
        {
            Name = "WaylandLayerShellEvents",
            IsBackground = true,
        };
        _eventThread = thread;
        thread.Start();
    }

    private void RunEventLoop()
    {
        while (!Volatile.Read(ref _disposed))
        {
            int fd;
            lock (_sync)
            {
                if (_disposed)
                {
                    return;
                }

                fd = _socketFd;
            }

            if (fd < 0)
            {
                Thread.Sleep(50);
                continue;
            }

            if (!WaitReadableFd(fd, 50))
            {
                continue;
            }

            lock (_sync)
            {
                if (_disposed || _socketFd != fd)
                {
                    continue;
                }

                try
                {
                    DrainIncomingEventsLocked();
                }
                catch (IOException)
                {
                    _connectionLost = true;
                }
                catch (ObjectDisposedException)
                {
                    return;
                }
            }
        }
    }

    private void AckConfigureLocked(uint serial)
    {
        var writer = new WaylandMessageWriter();
        writer.WriteUInt(serial);
        SendLocked(writer.Build(_layerSurfaceId, 6), null);
    }

    private void AttachAndDamageLocked(WaylandMessageWriter writer, uint bufferId, int width, int height)
    {
        writer.WriteUInt(bufferId);
        writer.WriteInt(0);
        writer.WriteInt(0);
        SendLocked(writer.Build(_surfaceId, 1), null);

        writer.WriteInt(0);
        writer.WriteInt(0);
        writer.WriteInt(width);
        writer.WriteInt(height);
        SendLocked(writer.Build(_surfaceId, 2), null);
    }

    private void CommitSurfaceLocked() => SendSingleOpcodeLocked(_surfaceId, 6);

    private uint AllocateIdLocked() => _nextId++;

    private void SendSingleOpcodeLocked(uint objectId, ushort opcode)
    {
        var writer = new WaylandMessageWriter();
        SendLocked(writer.Build(objectId, opcode), null);
    }

    private void SendLocked(byte[] packet, int? attachedFd)
    {
        if (_disposed || _socketFd < 0)
        {
            throw new ObjectDisposedException(nameof(WaylandLayerShellSurface));
        }

        if (!LinuxWaylandNative.SendPacket(_socketFd, packet, attachedFd))
        {
            int errno = Marshal.GetLastPInvokeError();
            DrainCompositorErrorsOnlyLocked();
            _connectionLost = true;
            throw new IOException($"Wayland: sendmsg failed (errno={errno}).");
        }
    }

    private void DrainCompositorErrorsOnlyLocked()
    {
        while (WaitReadable(0) && ReadMoreLocked())
        {
            while (TryDequeueMessageLocked(out WaylandIncomingMessage msg))
            {
                if (msg.ObjectId == DisplayId && msg.Opcode == 0)
                {
                    int offset = 0;
                    uint targetId = WaylandMessageReader.ReadUInt(msg.Payload, ref offset);
                    uint code = WaylandMessageReader.ReadUInt(msg.Payload, ref offset);
                    string message = WaylandMessageReader.ReadString(msg.Payload, ref offset);
#pragma warning disable CA1848
                    _logger.LogError(
                        "Wayland compositor protocol error on object {Obj} (code {Code}): {Message}",
                        targetId,
                        code,
                        message);
#pragma warning restore CA1848
                }
            }
        }
    }

    private bool WaitReadable(int timeoutMs) => WaitReadableFd(_socketFd, timeoutMs);

    private static unsafe bool WaitReadableFd(int fd, int timeoutMs)
    {
        if (fd < 0)
        {
            return false;
        }

        PollFd pfd = new()
        {
            Fd = fd,
            Events = LinuxWaylandNative.POLLIN,
            Revents = 0,
        };
        int result = LinuxWaylandNative.poll(&pfd, 1, timeoutMs);
        return result > 0 && (pfd.Revents & LinuxWaylandNative.POLLIN) != 0;
    }

    private unsafe bool ReadMoreLocked()
    {
        int available = _receiveBuffer.Length - _receiveCount;
        if (available <= 0 || _socketFd < 0)
        {
            return false;
        }

        fixed (byte* bufferPtr = _receiveBuffer)
        {
            nint received = LinuxWaylandNative.recv(
                _socketFd,
                bufferPtr + _receiveCount,
                (nuint)available,
                LinuxWaylandNative.MSG_DONTWAIT);
            if (received == 0)
            {
                _connectionLost = true;
                return false;
            }

            if (received < 0)
            {
                return false;
            }

            _receiveCount += (int)received;
            return true;
        }
    }

    private bool TryDequeueMessageLocked(out WaylandIncomingMessage message)
    {
        if (!WaylandMessageReader.TryReadMessage(_receiveBuffer.AsSpan(0, _receiveCount), out message, out int consumed))
        {
            return false;
        }

        int remaining = _receiveCount - consumed;
        if (remaining > 0)
        {
            Buffer.BlockCopy(_receiveBuffer, consumed, _receiveBuffer, 0, remaining);
        }

        _receiveCount = remaining;
        return true;
    }
}
