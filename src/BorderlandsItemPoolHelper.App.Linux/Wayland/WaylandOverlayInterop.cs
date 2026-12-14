using System;
using System.Runtime.InteropServices;
using System.Text;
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
    private const int PropModeReplace = 0;
    private const int ClientMessage = 33;
    private const nint SubstructureRedirectMask = 1 << 20;
    private const nint SubstructureNotifyMask = 1 << 19;
    private const nint NetWmStateAdd = 1;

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

        var handle = window.TryGetPlatformHandle();
        if (handle is not null && string.Equals(handle.HandleDescriptor, "XID", StringComparison.OrdinalIgnoreCase))
        {
            TryApplyX11OverlayHints(handle.Handle, clickThrough, logger);
        }
    }

    private static unsafe void TryApplyX11OverlayHints(nint xid, bool clickThrough, ILogger logger)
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

            ApplyEwmhOverlayAtoms(display, xid);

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
            logger.LogDebug(ex, "X11/Xext libraries unavailable for X11 fallback overlay hints.");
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

    private static unsafe void ApplyEwmhOverlayAtoms(nint display, nint xid)
    {
        nint wmWindowType = InternAtom(display, "_NET_WM_WINDOW_TYPE");
        nint typeNotification = InternAtom(display, "_NET_WM_WINDOW_TYPE_NOTIFICATION");
        nint atomType = InternAtom(display, "ATOM");
        if (wmWindowType != 0 && typeNotification != 0 && atomType != 0)
        {
            _ = XChangeProperty(display, xid, wmWindowType, atomType, 32, PropModeReplace, &typeNotification, 1);
        }

        nint wmState = InternAtom(display, "_NET_WM_STATE");
        nint stateAbove = InternAtom(display, "_NET_WM_STATE_ABOVE");
        nint stateSticky = InternAtom(display, "_NET_WM_STATE_STICKY");
        nint stateSkipTaskbar = InternAtom(display, "_NET_WM_STATE_SKIP_TASKBAR");
        nint stateSkipPager = InternAtom(display, "_NET_WM_STATE_SKIP_PAGER");

        if (wmState == 0 || atomType == 0)
        {
            return;
        }

        nint* states = stackalloc nint[4];
        int count = 0;
        if (stateAbove != 0)
        {
            states[count++] = stateAbove;
        }

        if (stateSticky != 0)
        {
            states[count++] = stateSticky;
        }

        if (stateSkipTaskbar != 0)
        {
            states[count++] = stateSkipTaskbar;
        }

        if (stateSkipPager != 0)
        {
            states[count++] = stateSkipPager;
        }

        if (count > 0)
        {
            _ = XChangeProperty(display, xid, wmState, atomType, 32, PropModeReplace, states, count);
        }

        nint root = XDefaultRootWindow(display);
        if (root != 0 && stateAbove != 0)
        {
            SendNetWmStateMessage(display, root, xid, wmState, stateAbove, stateSticky);
        }
    }

    private static unsafe void SendNetWmStateMessage(
        nint display,
        nint root,
        nint window,
        nint wmState,
        nint atom1,
        nint atom2)
    {
        XClientMessageEvent ev = default;
        ev.Type = ClientMessage;
        ev.Window = window;
        ev.MessageType = wmState;
        ev.Format = 32;
        ev.Data0 = NetWmStateAdd;
        ev.Data1 = atom1;
        ev.Data2 = atom2;
        ev.Data3 = 1;
        _ = XSendEvent(display, root, 0, SubstructureRedirectMask | SubstructureNotifyMask, &ev);
    }

    private static unsafe nint InternAtom(nint display, string name)
    {
        byte[] bytes = Encoding.ASCII.GetBytes(name + "\0");
        fixed (byte* ptr = bytes)
        {
            return XInternAtom(display, ptr, 0);
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct XClientMessageEvent
    {
        public int Type;
        public nuint Serial;
        public int SendEvent;
        public nint Display;
        public nint Window;
        public nint MessageType;
        public int Format;
        public nint Data0;
        public nint Data1;
        public nint Data2;
        public nint Data3;
        public nint Data4;
        private nint _pad0;
        private nint _pad1;
        private nint _pad2;
        private nint _pad3;
        private nint _pad4;
        private nint _pad5;
        private nint _pad6;
        private nint _pad7;
        private nint _pad8;
        private nint _pad9;
        private nint _pad10;
        private nint _pad11;
    }

    [LibraryImport("libX11.so.6")]
    private static partial nint XOpenDisplay(nint displayName);

    [LibraryImport("libX11.so.6")]
    private static partial int XCloseDisplay(nint display);

    [LibraryImport("libX11.so.6")]
    private static partial int XFlush(nint display);

    [LibraryImport("libX11.so.6")]
    private static partial nint XDefaultRootWindow(nint display);

    [LibraryImport("libX11.so.6")]
    private static unsafe partial nint XInternAtom(nint display, byte* atomName, int onlyIfExists);

    [LibraryImport("libX11.so.6")]
    private static unsafe partial int XChangeProperty(
        nint display,
        nint window,
        nint property,
        nint type,
        int format,
        int mode,
        nint* data,
        int nelements);

    [LibraryImport("libX11.so.6")]
    private static unsafe partial int XSendEvent(
        nint display,
        nint window,
        int propagate,
        nint eventMask,
        XClientMessageEvent* eventSend);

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
