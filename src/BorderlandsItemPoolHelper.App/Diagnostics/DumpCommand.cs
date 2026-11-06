using System;
using System.ComponentModel;
using System.IO;
using BorderlandsItemPoolHelper.GameHook;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace BorderlandsItemPoolHelper.App.Diagnostics;

#pragma warning disable CA1848
public static class DumpCommand
{
    public const string SwitchName = "--dump-map";

    public static bool IsRequested(ReadOnlySpan<string> args)
    {
        foreach (string arg in args)
        {
            if (string.Equals(arg, SwitchName, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    public static int Execute(IProcessLocator locator, GameHookOptions options, TextWriter output)
    {
        return Execute(locator, options, output, NullLogger.Instance);
    }

    public static int Execute(IProcessLocator locator, GameHookOptions options, TextWriter output, ILogger logger)
    {
        ArgumentNullException.ThrowIfNull(locator);
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(output);
        ArgumentNullException.ThrowIfNull(logger);

        try
        {
            using IProcessMemory? memory = locator.TryAttach(options.ProcessName);
            if (memory is null)
            {
                output.WriteLine($"Process '{options.ProcessName}' is not running.");
                logger.LogWarning("Dump requested but process {ProcessName} is not running.", options.ProcessName);
                return 1;
            }

            output.WriteLine(
                $"Attached to '{options.ProcessName}' (Base=0x{memory.MainModuleBase:X}, Size={memory.MainModuleSize}).");
            logger.LogInformation("Attached to {ProcessName} for dump.", options.ProcessName);

            var walker = new Ue3ObjectWalker(memory, options);
            output.WriteLine($"GObjects=0x{walker.GObjectsAddress:X} GNames=0x{walker.GNamesAddress:X}");

            string? mapCode = walker.FindPersistentMapCode();
            output.WriteLine($"PersistentMapCode={mapCode ?? "<none>"}");
            logger.LogInformation("Dump completed. PersistentMapCode={MapCode}.", mapCode ?? "<none>");

            return 0;
        }
        catch (Exception ex) when (ex is InvalidOperationException or FormatException or Win32Exception)
        {
            output.WriteLine($"ERROR: {ex.Message}");
            logger.LogError(ex, "Dump command failed.");
            return 2;
        }
    }
}
#pragma warning restore CA1848

