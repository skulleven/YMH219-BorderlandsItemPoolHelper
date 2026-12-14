using System;
using System.Runtime.InteropServices;
using Avalonia.Controls;
using Microsoft.Extensions.Logging;

namespace BorderlandsItemPoolHelper.App.Linux.Wayland;

public enum LinuxDisplayServer
{
    Unknown,
    Wayland,
    X11,
}

public static partial class WaylandOverlayInterop
{
    private const int ShapeInput = 2;
    private const int ShapeSet = 0;

    public static LinuxDisplayServer DetectDisplayServer()
    {
        if (!string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("WAYLAND_DISPLAY")))
        {
            return LinuxDisplayServer.Wayland;
        }

        string? sessionType = Environment.GetEnvironmentVariable("XDG_SESSION_TYPE");
        if (string.Equals(sessionType, "wayland", StringComparison.OrdinalIgnoreCase))
        {
            return LinuxDisplayServer.Wayland;
        }

        if (!string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("DISPLAY"))
            || string.Equals(sessionType, "x11", StringComparison.OrdinalIgnoreCase))
        {
            return LinuxDisplayServer.X11;
        }

        return LinuxDisplayServer.Unknown;
    }

    public static bool IsKdePlasmaSession()
    {
        string? desktop = Environment.GetEnvironmentVariable("XDG_CURRENT_DESKTOP");
        if (!string.IsNullOrWhiteSpace(desktop)
            && desktop.Contains("KDE", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        return !string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("KDE_FULL_SESSION"));
    }

    public static void ConfigureOverlayWindow(Window window, bool clickThrough, ILogger logger)
    {
        ArgumentNullException.ThrowIfNull(window);
        ArgumentNullException.ThrowIfNull(logger);

        window.Topmost = true;
        window.ShowInTaskbar = false;
        window.IsHitTestVisible = !clickThrough;

        if (!OperatingSystem.IsLinux())
        {
            return;
        }

        LinuxDisplayServer server = DetectDisplayServer();
        bool isKde = IsKdePlasmaSession();
        var handle = window.TryGetPlatformHandle();

        if (handle is not null && string.Equals(handle.HandleDescriptor, "XID", StringComparison.OrdinalIgnoreCase))
        {
            TryApplyX11ClickThrough(handle.Handle, clickThrough, logger);
            return;
        }

        if (server == LinuxDisplayServer.Wayland)
        {
#pragma warning disable CA1848
            logger.LogInformation(
                "Wayland overlay mode ({Desktop}); clickThrough={ClickThrough}. For KDE Plasma Wayland with Proton/XWayland, set a KWin Window Rule matching title 'ECHO-net Overlay' -> Keep Above Others = Force Yes (and borderless/windowed mode in Borderlands 2).",
                isKde ? "KDE Plasma" : "Wayland",
                clickThrough);
#pragma warning restore CA1848
        }
    }

    private static void TryApplyX11ClickThrough(nint xid, bool clickThrough, ILogger logger)
    {
        if (xid == 0)
        {
            return;
        }

        nint display = nint.Zero;
        try
        {
            display = XOpenDisplay(nint.Zero);
            if (display == nint.Zero)
            {
                return;
            }

            if (clickThrough)
            {
                XShapeCombineRectangles(display, xid, ShapeInput, 0, 0, nint.Zero, 0, ShapeSet, 0);
            }
            else
            {
                XShapeCombineMask(display, xid, ShapeInput, 0, 0, nint.Zero, ShapeSet);
            }

            _ = XFlush(display);
        }
        catch (DllNotFoundException ex)
        {
#pragma warning disable CA1848
            logger.LogDebug(ex, "X11/Xext libraries unavailable for XWayland input shape.");
#pragma warning restore CA1848
        }
        finally
        {
            if (display != nint.Zero)
            {
                _ = XCloseDisplay(display);
            }
        }
    }

    [LibraryImport("libX11.so.6")]
    private static partial nint XOpenDisplay(nint displayName);

    [LibraryImport("libX11.so.6")]
    private static partial int XCloseDisplay(nint display);

    [LibraryImport("libX11.so.6")]
    private static partial int XFlush(nint display);

    [LibraryImport("libXext.so.6")]
    private static partial void XShapeCombineRectangles(
        nint display,
        nint window,
        int destKind,
        int xOff,
        int yOff,
        nint rectangles,
        int nRects,
        int op,
        int ordering);

    [LibraryImport("libXext.so.6")]
    private static partial void XShapeCombineMask(
        nint display,
        nint window,
        int destKind,
        int xOff,
        int yOff,
        nint src,
        int op);
}

