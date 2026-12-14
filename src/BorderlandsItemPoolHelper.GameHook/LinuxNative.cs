using System.Runtime.InteropServices;

namespace BorderlandsItemPoolHelper.GameHook;

internal static partial class LinuxNative
{
    [StructLayout(LayoutKind.Sequential)]
    internal struct Iovec
    {
        public nint Base;
        public nuint Length;
    }

    public const int EPERM = 1;

    public const int EACCES = 13;

    [LibraryImport("libc", SetLastError = true)]
    public static unsafe partial nint process_vm_readv(int pid, Iovec* localIov, nuint liovcnt, Iovec* remoteIov, nuint riovcnt, nuint flags);

    [LibraryImport("libc", SetLastError = true)]
    public static partial int kill(int pid, int sig);
}

