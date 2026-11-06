using System;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace BorderlandsItemPoolHelper.GameHook;

public interface IProcessMemory : IDisposable
{
    bool IsAlive { get; }
    nint MainModuleBase { get; }
    int MainModuleSize { get; }
    bool TryRead(nint address, Span<byte> buffer);
}

public interface IProcessLocator
{
    IProcessMemory? TryAttach(string processName);
}

internal static partial class NativeMethods
{
    public const uint PROCESS_VM_READ = 0x0010;
    public const uint PROCESS_QUERY_LIMITED_INFORMATION = 0x1000;
    public const uint STILL_ACTIVE = 259;

    [LibraryImport("kernel32.dll", SetLastError = true)]
    public static partial SafeProcessHandle OpenProcess(uint dwDesiredAccess, [MarshalAs(UnmanagedType.Bool)] bool bInheritHandle, int dwProcessId);

    [LibraryImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static unsafe partial bool ReadProcessMemory(SafeProcessHandle hProcess, nint lpBaseAddress, byte* lpBuffer, nuint nSize, out nuint lpNumberOfBytesRead);

    [LibraryImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool GetExitCodeProcess(SafeProcessHandle hProcess, out uint lpExitCode);
}

