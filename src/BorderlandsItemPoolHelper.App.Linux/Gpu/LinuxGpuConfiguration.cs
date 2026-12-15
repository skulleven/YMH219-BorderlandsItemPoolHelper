using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using Avalonia;

namespace BorderlandsItemPoolHelper.App.Linux.Gpu;

public enum GpuVendor
{
    Unknown,
    Intel,
    Nvidia,
    Amd,
}

public enum GpuTopology
{
    Unknown,
    SingleIntel,
    SingleNvidia,
    SingleAmd,
    HybridNvidiaIntel,
    HybridNvidiaAmd,
    MultiGpuOther,
}

public enum GpuPreference
{
    Auto,
    Integrated,
    NvidiaOffload,
    Software,
}

public sealed record DrmGpuDevice(string CardName, GpuVendor Vendor, string VendorHex, bool IsBootVga);

public sealed record GpuProfile(
    GpuTopology Topology,
    IReadOnlyList<DrmGpuDevice> Devices,
    int? NvidiaDriverMajor,
    bool ExplicitSyncSupported,
    bool PrimeOffloadEnvActive,
    string Summary);

public static class LinuxGpuConfiguration
{
    private const string DrmRoot = "/sys/class/drm";
    private const string NvidiaVersionPath = "/sys/module/nvidia/version";
    private const int ExplicitSyncMinMajor = 555;

    public static GpuVendor ParseVendorId(string? vendorHex)
    {
        if (string.IsNullOrWhiteSpace(vendorHex))
        {
            return GpuVendor.Unknown;
        }

        return vendorHex.Trim().ToLowerInvariant() switch
        {
            "0x8086" => GpuVendor.Intel,
            "0x10de" => GpuVendor.Nvidia,
            "0x1002" => GpuVendor.Amd,
            _ => GpuVendor.Unknown,
        };
    }

    public static GpuTopology ClassifyTopology(IReadOnlyList<DrmGpuDevice> devices)
    {
        ArgumentNullException.ThrowIfNull(devices);

        if (devices.Count == 0)
        {
            return GpuTopology.Unknown;
        }

        bool hasNvidia = devices.Any(d => d.Vendor == GpuVendor.Nvidia);
        bool hasIntel = devices.Any(d => d.Vendor == GpuVendor.Intel);
        bool hasAmd = devices.Any(d => d.Vendor == GpuVendor.Amd);

        if (hasNvidia && hasIntel)
        {
            return GpuTopology.HybridNvidiaIntel;
        }

        if (hasNvidia && hasAmd)
        {
            return GpuTopology.HybridNvidiaAmd;
        }

        List<GpuVendor> knownVendors = devices
            .Select(d => d.Vendor)
            .Where(v => v != GpuVendor.Unknown)
            .Distinct()
            .ToList();

        if (knownVendors.Count > 1)
        {
            return GpuTopology.MultiGpuOther;
        }

        if (knownVendors.Count == 1)
        {
            return knownVendors[0] switch
            {
                GpuVendor.Intel => GpuTopology.SingleIntel,
                GpuVendor.Nvidia => GpuTopology.SingleNvidia,
                GpuVendor.Amd => GpuTopology.SingleAmd,
                _ => GpuTopology.Unknown,
            };
        }

        return GpuTopology.Unknown;
    }

    public static int? ParseNvidiaDriverMajor(string? versionText)
    {
        if (string.IsNullOrWhiteSpace(versionText))
        {
            return null;
        }

        string trimmed = versionText.Trim();
        int dotIndex = trimmed.IndexOf('.', StringComparison.Ordinal);
        if (dotIndex <= 0)
        {
            return null;
        }

        string majorPart = trimmed[..dotIndex];
        return int.TryParse(majorPart, NumberStyles.Integer, CultureInfo.InvariantCulture, out int major)
            ? major
            : null;
    }

    public static GpuPreference ParsePreference(string[] args, string? envValue)
    {
        ArgumentNullException.ThrowIfNull(args);

        string? candidate = ExtractArgPreference(args);
        if (candidate is null && !string.IsNullOrWhiteSpace(envValue))
        {
            candidate = envValue;
        }

        return NormalizePreference(candidate);
    }

    public static GpuProfile DetectFromSystem()
    {
        if (!RuntimeInformation.IsOSPlatform(OSPlatform.Linux) || !Directory.Exists(DrmRoot))
        {
            return new GpuProfile(
                GpuTopology.Unknown,
                Array.Empty<DrmGpuDevice>(),
                null,
                false,
                IsPrimeOffloadEnvActive(),
                "Unknown GPU topology (non-Linux or /sys/class/drm unavailable)");
        }

        List<DrmGpuDevice> devices = ScanDrmDevices();
        GpuTopology topology = ClassifyTopology(devices);
        (int? nvidiaMajor, bool explicitSync) = ReadNvidiaDriverInfo();
        bool primeOffload = IsPrimeOffloadEnvActive();
        string summary = BuildSummary(topology, devices, nvidiaMajor, explicitSync);
        return new GpuProfile(topology, devices, nvidiaMajor, explicitSync, primeOffload, summary);
    }

    public static void ApplyEnvironmentPolicy(GpuProfile profile, GpuPreference preference)
    {
        ArgumentNullException.ThrowIfNull(profile);

        switch (preference)
        {
            case GpuPreference.NvidiaOffload:
                Environment.SetEnvironmentVariable("__NV_PRIME_RENDER_OFFLOAD", "1");
                Environment.SetEnvironmentVariable("__GLX_VENDOR_LIBRARY_NAME", "nvidia");
                Environment.SetEnvironmentVariable("__VK_LAYER_NV_optimus", "NVIDIA_only");
                break;

            case GpuPreference.Integrated:
            case GpuPreference.Software:
                ClearNvidiaOffloadEnvironment();
                Environment.SetEnvironmentVariable("DRI_PRIME", null);
                break;

            case GpuPreference.Auto:
                if (profile.Topology is GpuTopology.HybridNvidiaIntel or GpuTopology.HybridNvidiaAmd)
                {
                    ClearNvidiaOffloadEnvironment();
                    Environment.SetEnvironmentVariable("DRI_PRIME", null);
                }

                break;
        }
    }

    public static X11PlatformOptions BuildX11PlatformOptions(GpuProfile profile, GpuPreference preference)
    {
        ArgumentNullException.ThrowIfNull(profile);

        var options = new X11PlatformOptions
        {
            UseDBusMenu = false,
            UseDBusFilePicker = false,
        };

        options.RenderingMode = preference switch
        {
            GpuPreference.Software => [X11RenderingMode.Software],
            GpuPreference.NvidiaOffload => [X11RenderingMode.Glx, X11RenderingMode.Software],
            GpuPreference.Integrated => [X11RenderingMode.Egl, X11RenderingMode.Software],
            GpuPreference.Auto when profile.Topology is GpuTopology.HybridNvidiaIntel or GpuTopology.HybridNvidiaAmd
                => [X11RenderingMode.Software, X11RenderingMode.Egl],
            _ => [X11RenderingMode.Egl, X11RenderingMode.Glx, X11RenderingMode.Software],
        };

        return options;
    }

    public static string FormatDiagnosticReport(GpuProfile profile, GpuPreference preference)
    {
        ArgumentNullException.ThrowIfNull(profile);

        using var writer = new StringWriter(CultureInfo.InvariantCulture);
        writer.WriteLine("=== Linux Multi-GPU & Wayland Diagnostic Report ===");
        writer.WriteLine($"Topology: {profile.Topology}");
        writer.WriteLine($"Summary:  {profile.Summary}");
        writer.WriteLine($"Helper GPU Policy: {preference}");
        writer.WriteLine();

        writer.WriteLine("DRM Devices:");
        if (profile.Devices.Count == 0)
        {
            writer.WriteLine("  (none detected)");
        }
        else
        {
            foreach (DrmGpuDevice device in profile.Devices.OrderBy(d => d.CardName, StringComparer.Ordinal))
            {
                string bootTag = device.IsBootVga ? " [boot_vga]" : string.Empty;
                writer.WriteLine($"  {device.CardName}: {device.Vendor} ({device.VendorHex}){bootTag}");
            }
        }

        writer.WriteLine();
        writer.WriteLine("NVIDIA Driver:");
        if (profile.NvidiaDriverMajor.HasValue)
        {
            int major = profile.NvidiaDriverMajor.Value;
            writer.WriteLine($"  Major Version: {major}");
            writer.WriteLine(major >= ExplicitSyncMinMajor
                ? $"  Explicit Sync: SUPPORTED ({major} >= {ExplicitSyncMinMajor})"
                : $"  Explicit Sync: WARNING ({major} < {ExplicitSyncMinMajor}; upgrade to >= 555 for smooth Wayland/XWayland)");
        }
        else
        {
            writer.WriteLine("  (not detected)");
        }

        writer.WriteLine();
        writer.WriteLine($"PRIME Offload Env Active: {(profile.PrimeOffloadEnvActive ? "yes" : "no")}");
        writer.WriteLine("Recommended Steam Launch Options for Borderlands 2 (Proton):");
        writer.WriteLine(profile.Topology is GpuTopology.HybridNvidiaIntel or GpuTopology.HybridNvidiaAmd
            ? "  __NV_PRIME_RENDER_OFFLOAD=1 __GLX_VENDOR_LIBRARY_NAME=nvidia __VK_LAYER_NV_optimus=NVIDIA_only %command%"
            : "  %command%");

        return writer.ToString();
    }

    private static string? ExtractArgPreference(string[] args)
    {
        const string prefix = "--gpu=";
        for (int i = 0; i < args.Length; i++)
        {
            string arg = args[i];
            if (arg.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            {
                return arg[prefix.Length..];
            }

            if (string.Equals(arg, "--gpu", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length)
            {
                return args[i + 1];
            }
        }

        return null;
    }

    private static GpuPreference NormalizePreference(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return GpuPreference.Auto;
        }

        return value.Trim().ToLowerInvariant() switch
        {
            "auto" => GpuPreference.Auto,
            "intel" or "igpu" or "integrated" => GpuPreference.Integrated,
            "nvidia" or "dgpu" or "prime" or "offload" => GpuPreference.NvidiaOffload,
            "software" or "cpu" => GpuPreference.Software,
            _ => GpuPreference.Auto,
        };
    }

    private static List<DrmGpuDevice> ScanDrmDevices()
    {
        var results = new List<DrmGpuDevice>();

        try
        {
            foreach (string directory in Directory.EnumerateDirectories(DrmRoot, "card*"))
            {
                string cardName = Path.GetFileName(directory);
                if (cardName.Contains('-', StringComparison.Ordinal))
                {
                    continue;
                }

                string? vendorHex = TryReadTrimmedLine(Path.Combine(directory, "device", "vendor"));
                GpuVendor vendor = ParseVendorId(vendorHex);
                if (vendor == GpuVendor.Unknown)
                {
                    continue;
                }

                string? bootVgaRaw = TryReadTrimmedLine(Path.Combine(directory, "device", "boot_vga"));
                bool isBootVga = string.Equals(bootVgaRaw, "1", StringComparison.Ordinal);
                results.Add(new DrmGpuDevice(cardName, vendor, vendorHex!.Trim(), isBootVga));
            }
        }
        catch (IOException)
        {
            results.Clear();
        }
        catch (UnauthorizedAccessException)
        {
            results.Clear();
        }

        return results.OrderBy(d => d.CardName, StringComparer.Ordinal).ToList();
    }

    private static (int? Major, bool ExplicitSync) ReadNvidiaDriverInfo()
    {
        string? versionText = TryReadTrimmedLine(NvidiaVersionPath);
        int? major = ParseNvidiaDriverMajor(versionText);
        return (major, major.HasValue && major.Value >= ExplicitSyncMinMajor);
    }

    private static string? TryReadTrimmedLine(string path)
    {
        try
        {
            return File.Exists(path) ? File.ReadAllText(path).Trim() : null;
        }
        catch (IOException)
        {
            return null;
        }
        catch (UnauthorizedAccessException)
        {
            return null;
        }
    }

    private static bool IsPrimeOffloadEnvActive()
    {
        string? offload = Environment.GetEnvironmentVariable("__NV_PRIME_RENDER_OFFLOAD");
        string? glxVendor = Environment.GetEnvironmentVariable("__GLX_VENDOR_LIBRARY_NAME");
        return string.Equals(offload, "1", StringComparison.Ordinal)
            || string.Equals(glxVendor, "nvidia", StringComparison.OrdinalIgnoreCase);
    }

    private static void ClearNvidiaOffloadEnvironment()
    {
        Environment.SetEnvironmentVariable("__NV_PRIME_RENDER_OFFLOAD", null);
        Environment.SetEnvironmentVariable("__GLX_VENDOR_LIBRARY_NAME", null);
        Environment.SetEnvironmentVariable("__VK_LAYER_NV_optimus", null);
    }

    private static string BuildSummary(
        GpuTopology topology,
        IReadOnlyList<DrmGpuDevice> devices,
        int? nvidiaMajor,
        bool explicitSync) => topology switch
        {
            GpuTopology.HybridNvidiaIntel => $"Hybrid Intel (iGPU) + NVIDIA (dGPU{FormatNvidiaDriver(nvidiaMajor)}, {FormatExplicitSync(explicitSync)})",
            GpuTopology.HybridNvidiaAmd => $"Hybrid AMD (iGPU) + NVIDIA (dGPU{FormatNvidiaDriver(nvidiaMajor)}, {FormatExplicitSync(explicitSync)})",
            GpuTopology.SingleNvidia => $"Single NVIDIA{FormatNvidiaDriver(nvidiaMajor)} ({FormatExplicitSync(explicitSync)})",
            GpuTopology.SingleIntel => "Single Intel",
            GpuTopology.SingleAmd => "Single AMD",
            GpuTopology.MultiGpuOther => $"Multi-GPU ({string.Join(", ", devices.Select(d => d.Vendor).Distinct())})",
            _ => "Unknown GPU topology",
        };

    private static string FormatNvidiaDriver(int? major)
        => major.HasValue ? $", driver {major.Value}" : string.Empty;

    private static string FormatExplicitSync(bool explicitSync)
        => explicitSync ? "Explicit Sync OK" : "Explicit Sync < 555";
}

