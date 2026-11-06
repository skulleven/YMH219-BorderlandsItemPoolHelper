using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using Microsoft.Extensions.Logging;
using Microsoft.Win32.SafeHandles;

namespace BorderlandsItemPoolHelper.GameHook;

#pragma warning disable CA1848
public sealed class Win32ProcessMemory : IProcessMemory
{
    private readonly SafeProcessHandle _handle;
    private bool _disposed;

    public Win32ProcessMemory(SafeProcessHandle handle, nint mainModuleBase, int mainModuleSize)
    {
        ArgumentNullException.ThrowIfNull(handle);

        if (handle.IsInvalid || handle.IsClosed)
        {
            throw new ArgumentException("Process handle is invalid or closed.", nameof(handle));
        }

        if (mainModuleBase <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(mainModuleBase));
        }

        if (mainModuleSize <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(mainModuleSize));
        }

        _handle = handle;
        MainModuleBase = mainModuleBase;
        MainModuleSize = mainModuleSize;
    }

    public bool IsAlive
    {
        get
        {
            if (_disposed || _handle.IsInvalid || _handle.IsClosed)
            {
                return false;
            }

            bool ok = NativeMethods.GetExitCodeProcess(_handle, out uint code);
            return ok && code == NativeMethods.STILL_ACTIVE;
        }
    }

    public nint MainModuleBase { get; }

    public int MainModuleSize { get; }

    public bool TryRead(nint address, Span<byte> buffer)
    {
        if (_disposed || address <= 0)
        {
            return false;
        }

        if (buffer.IsEmpty)
        {
            return true;
        }

        unsafe
        {
            fixed (byte* ptr = buffer)
            {
                bool ok = NativeMethods.ReadProcessMemory(_handle, address, ptr, (nuint)buffer.Length, out nuint bytesRead);
                return ok && bytesRead == (nuint)buffer.Length;
            }
        }
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _handle.Dispose();
    }
}

public sealed class Win32ProcessLocator : IProcessLocator
{
    private readonly ILogger<Win32ProcessLocator> _logger;

    public Win32ProcessLocator(ILogger<Win32ProcessLocator> logger)
    {
        ArgumentNullException.ThrowIfNull(logger);
        _logger = logger;
    }

    public static string NormalizeProcessName(string processName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(processName);

        string trimmed = processName.Trim();
        if (trimmed.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
        {
            trimmed = trimmed[..^4].Trim();
        }

        if (string.IsNullOrWhiteSpace(trimmed))
        {
            throw new ArgumentException("Process name cannot be empty.", nameof(processName));
        }

        return trimmed;
    }

    public IProcessMemory? TryAttach(string processName)
    {
        string normalized = NormalizeProcessName(processName);
        Process[] processes = Process.GetProcessesByName(normalized);

        try
        {
            if (processes.Length == 0)
            {
                return null;
            }

            if (processes.Length > 1)
            {
                _logger.LogWarning(
                    "Found {Count} processes named '{ProcessName}'; attempting to attach.",
                    processes.Length,
                    normalized);
            }

            Win32Exception? lastError = null;
            foreach (Process process in processes)
            {
                IProcessMemory? attached = TryAttachSingle(process, normalized, ref lastError);
                if (attached is not null)
                {
                    return attached;
                }
            }

            if (lastError is not null)
            {
                throw lastError;
            }

            return null;
        }
        finally
        {
            foreach (Process process in processes)
            {
                process.Dispose();
            }
        }
    }

    private IProcessMemory? TryAttachSingle(Process process, string processName, ref Win32Exception? lastError)
    {
        SafeProcessHandle? handle = null;
        try
        {
            if (HasExited(process))
            {
                return null;
            }

            nint baseAddress = process.MainModule?.BaseAddress ?? 0;
            int moduleSize = process.MainModule?.ModuleMemorySize ?? 0;
            if (baseAddress <= 0 || moduleSize <= 0)
            {
                return null;
            }

            handle = NativeMethods.OpenProcess(
                NativeMethods.PROCESS_VM_READ | NativeMethods.PROCESS_QUERY_LIMITED_INFORMATION,
                false,
                process.Id);

            if (handle.IsInvalid)
            {
                int error = Marshal.GetLastWin32Error();
                handle.Dispose();
                handle = null;
                LogAttachFailure(processName, error);
                lastError = new Win32Exception(error, $"Failed to attach to process '{processName}'.");
                return null;
            }

            Win32ProcessMemory memory = new(handle, baseAddress, moduleSize);
            handle = null;
            return memory;
        }
        catch (Exception ex) when (ex is Win32Exception or InvalidOperationException)
        {
            handle?.Dispose();
            handle = null;

            if (HasExited(process))
            {
                return null;
            }

            int error = ex is Win32Exception win32 ? win32.NativeErrorCode : Marshal.GetLastWin32Error();
            LogAttachFailure(processName, error);
            lastError = new Win32Exception(error, $"Failed to attach to process '{processName}'.");
            return null;
        }
        finally
        {
            handle?.Dispose();
        }
    }

    private static bool HasExited(Process process)
    {
        try
        {
            return process.HasExited;
        }
        catch (Exception ex) when (ex is InvalidOperationException or Win32Exception)
        {
            return true;
        }
    }

    private void LogAttachFailure(string processName, int error)
    {
        _logger.LogError(
            "Failed to attach to process '{ProcessName}' (Win32 error {ErrorCode}).",
            processName,
            error);
    }
}
#pragma warning restore CA1848
