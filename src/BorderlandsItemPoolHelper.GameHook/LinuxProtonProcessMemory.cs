using System;
using System.ComponentModel;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using Microsoft.Extensions.Logging;

namespace BorderlandsItemPoolHelper.GameHook;

public sealed class LinuxProtonProcessMemory : IProcessMemory
{
    private readonly int _pid;
    private bool _disposed;

    public LinuxProtonProcessMemory(int pid, nint mainModuleBase, int mainModuleSize)
    {
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(pid, 0);
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(mainModuleBase, 0);
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(mainModuleSize, 0);

        _pid = pid;
        MainModuleBase = mainModuleBase;
        MainModuleSize = mainModuleSize;
    }

    public int ProcessId => _pid;

    public nint MainModuleBase { get; }

    public int MainModuleSize { get; }

    public bool IsAlive
    {
        get
        {
            if (_disposed || !OperatingSystem.IsLinux())
            {
                return false;
            }

            if (LinuxNative.kill(_pid, 0) != 0)
            {
                return false;
            }

            string statPath = $"/proc/{_pid}/stat";
            string content;
            try
            {
                content = File.ReadAllText(statPath);
            }
            catch (IOException)
            {
                return false;
            }
            catch (UnauthorizedAccessException)
            {
                return false;
            }

            int closeParen = content.LastIndexOf(')');
            if (closeParen < 0 || closeParen >= content.Length - 1)
            {
                return false;
            }

            int stateIndex = closeParen + 1;
            while (stateIndex < content.Length && char.IsWhiteSpace(content[stateIndex]))
            {
                stateIndex++;
            }

            if (stateIndex >= content.Length)
            {
                return false;
            }

            return content[stateIndex] != 'Z';
        }
    }

    public bool TryRead(nint address, Span<byte> buffer)
    {
        if (_disposed || address <= 0 || !OperatingSystem.IsLinux())
        {
            return false;
        }

        if (buffer.IsEmpty)
        {
            return true;
        }

        unsafe
        {
            fixed (byte* pinned = buffer)
            {
                var local = new LinuxNative.Iovec
                {
                    Base = (nint)pinned,
                    Length = (nuint)buffer.Length,
                };
                var remote = new LinuxNative.Iovec
                {
                    Base = address,
                    Length = (nuint)buffer.Length,
                };

                nint bytesRead = LinuxNative.process_vm_readv(_pid, &local, 1, &remote, 1, 0);
                return bytesRead == (nint)buffer.Length;
            }
        }
    }

    public void Dispose()
    {
        _disposed = true;
    }
}

public sealed class LinuxProtonProcessLocator : IProcessLocator
{
    private readonly ILogger<LinuxProtonProcessLocator> _logger;

    public LinuxProtonProcessLocator(ILogger<LinuxProtonProcessLocator> logger)
    {
        ArgumentNullException.ThrowIfNull(logger);
        _logger = logger;
    }

    public static string NormalizeExecutableName(string processName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(processName);

        string trimmed = processName.Trim();
        if (!trimmed.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
        {
            trimmed += ".exe";
        }

        if (trimmed.Length <= 4)
        {
            throw new ArgumentException("Executable name must contain at least one character before '.exe'.", nameof(processName));
        }

        return trimmed;
    }

    public static bool IsProtonWindowsCommandLine(string cmdlineRaw, string exeName)
    {
        if (string.IsNullOrWhiteSpace(cmdlineRaw) || string.IsNullOrWhiteSpace(exeName))
        {
            return false;
        }

        string[] parts = cmdlineRaw.Split('\0');
        string argv0 = string.Empty;
        foreach (string part in parts)
        {
            if (!string.IsNullOrEmpty(part))
            {
                argv0 = part;
                break;
            }
        }

        if (argv0.Length == 0 || !argv0.EndsWith(exeName, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        if (argv0.Length == exeName.Length)
        {
            return true;
        }

        char preceding = argv0[argv0.Length - exeName.Length - 1];
        return preceding is '\\' or '/';
    }

    public static (nint BaseAddress, int ModuleSize)? ParseProcMapsForPeModule(string mapsContent, string exeName)
    {
        if (string.IsNullOrWhiteSpace(mapsContent) || string.IsNullOrWhiteSpace(exeName))
        {
            return null;
        }

        ulong minStart = ulong.MaxValue;
        ulong maxEnd = 0;
        bool matched = false;

        string[] lines = mapsContent.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries);
        foreach (string line in lines)
        {
            if (!TryParseMapsLine(line, out ulong start, out ulong end, out string pathname))
            {
                continue;
            }

            if (!MatchesExecutable(pathname, exeName))
            {
                continue;
            }

            matched = true;
            if (start < minStart)
            {
                minStart = start;
            }

            if (end > maxEnd)
            {
                maxEnd = end;
            }
        }

        if (!matched || maxEnd <= minStart)
        {
            return null;
        }

        ulong size = maxEnd - minStart;
        if (size > int.MaxValue)
        {
            return null;
        }

        return ((nint)minStart, (int)size);
    }

    private static bool TryParseMapsLine(string line, out ulong start, out ulong end, out string pathname)
    {
        start = 0;
        end = 0;
        pathname = string.Empty;

        int firstSpace = line.IndexOf(' ', StringComparison.Ordinal);
        if (firstSpace <= 0)
        {
            return false;
        }

        string range = line[..firstSpace];
        int dash = range.IndexOf('-', StringComparison.Ordinal);
        if (dash <= 0 || dash >= range.Length - 1)
        {
            return false;
        }

        if (!ulong.TryParse(range[..dash], NumberStyles.HexNumber, CultureInfo.InvariantCulture, out start)
            || !ulong.TryParse(range[(dash + 1)..], NumberStyles.HexNumber, CultureInfo.InvariantCulture, out end))
        {
            return false;
        }

        // Field layout after start-end: perms (1), offset (2), dev (3), inode (4), [pathname...].
        int fieldIndex = 0;
        int cursor = firstSpace + 1;
        while (cursor < line.Length && fieldIndex < 4)
        {
            while (cursor < line.Length && line[cursor] == ' ')
            {
                cursor++;
            }

            int nextSpace = line.IndexOf(' ', cursor);
            if (nextSpace < 0)
            {
                return false;
            }

            cursor = nextSpace + 1;
            fieldIndex++;

            if (fieldIndex == 4)
            {
                string rest = line[cursor..].Trim();
                pathname = rest;
                return pathname.Length > 0;
            }
        }

        return false;
    }

    private static bool MatchesExecutable(string pathname, string exeName)
    {
        if (pathname.Length == 0)
        {
            return false;
        }

        return pathname.Equals(exeName, StringComparison.OrdinalIgnoreCase)
            || pathname.EndsWith("/" + exeName, StringComparison.OrdinalIgnoreCase)
            || pathname.EndsWith("\\" + exeName, StringComparison.OrdinalIgnoreCase);
    }

    public IProcessMemory? TryAttach(string processName)
    {
        ArgumentNullException.ThrowIfNull(processName);
        string exeName = NormalizeExecutableName(processName);

        if (!OperatingSystem.IsLinux() || !Directory.Exists("/proc"))
        {
            return null;
        }

        string[] procEntries;
        try
        {
            procEntries = Directory.GetDirectories("/proc");
        }
        catch (IOException ex)
        {
#pragma warning disable CA1848
            _logger.LogError(ex, "Failed to enumerate /proc while looking for Proton process '{ExeName}'.", exeName);
#pragma warning restore CA1848
            return null;
        }

        foreach (string entry in procEntries)
        {
            string name = Path.GetFileName(entry);
            if (!int.TryParse(name, NumberStyles.None, CultureInfo.InvariantCulture, out int pid))
            {
                continue;
            }

            IProcessMemory? result = TryAttachToPid(pid, exeName);
            if (result is not null)
            {
                return result;
            }
        }

        return null;
    }

    private IProcessMemory? TryAttachToPid(int pid, string exeName)
    {
        string cmdline;
        try
        {
            cmdline = File.ReadAllText($"/proc/{pid}/cmdline");
        }
        catch (IOException)
        {
            return null;
        }
        catch (UnauthorizedAccessException)
        {
            return null;
        }

        if (!IsProtonWindowsCommandLine(cmdline, exeName))
        {
            return null;
        }

        string maps;
        try
        {
            maps = File.ReadAllText($"/proc/{pid}/maps");
        }
        catch (IOException)
        {
            return null;
        }
        catch (UnauthorizedAccessException)
        {
            return null;
        }

        (nint BaseAddress, int ModuleSize)? span = ParseProcMapsForPeModule(maps, exeName);
        if (span is null)
        {
            return null;
        }

        var mem = new LinuxProtonProcessMemory(pid, span.Value.BaseAddress, span.Value.ModuleSize);

        Span<byte> header = stackalloc byte[2];
        if (!mem.TryRead(span.Value.BaseAddress, header))
        {
            int errno = Marshal.GetLastPInvokeError();
            mem.Dispose();

            if (errno is LinuxNative.EPERM or LinuxNative.EACCES)
            {
#pragma warning disable CA1848
                _logger.LogError(
                    "Permission denied reading Proton process '{ExeName}' (PID {Pid}); errno {Errno}. Grant CAP_SYS_PTRACE or set kernel.yama.ptrace_scope=0.",
                    exeName,
                    pid,
                    errno);
#pragma warning restore CA1848
                throw new Win32Exception(
                    errno,
                    $"Permission denied reading Proton process '{exeName}' (PID {pid}). Grant CAP_SYS_PTRACE or set kernel.yama.ptrace_scope=0.");
            }

            return null;
        }

        if (header[0] == (byte)'M' && header[1] == (byte)'Z')
        {
#pragma warning disable CA1848
            _logger.LogInformation(
                "Attached to Proton process '{ExeName}' (PID {Pid}) at base 0x{Base:X} size 0x{Size:X}.",
                exeName,
                pid,
                (ulong)span.Value.BaseAddress,
                span.Value.ModuleSize);
#pragma warning restore CA1848
            return mem;
        }

        mem.Dispose();
        return null;
    }
}

