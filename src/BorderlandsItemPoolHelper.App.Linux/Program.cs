using System;
using System.Linq;
using System.Threading;
using Avalonia;
using BorderlandsItemPoolHelper.App.Linux.Gpu;
using BorderlandsItemPoolHelper.App.Linux.Wayland;
using BorderlandsItemPoolHelper.Core;
using BorderlandsItemPoolHelper.Data;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace BorderlandsItemPoolHelper.App.Linux;

public static class Program
{
    internal static IHost? ActiveHost { get; private set; }

    internal static GpuProfile ActiveGpuProfile { get; private set; } = LinuxGpuConfiguration.DetectFromSystem();

    internal static GpuPreference ActiveGpuPreference { get; private set; } = GpuPreference.Auto;

    [STAThread]
    public static int Main(string[] args)
    {
        ArgumentNullException.ThrowIfNull(args);

        ActiveGpuProfile = LinuxGpuConfiguration.DetectFromSystem();
        ActiveGpuPreference = LinuxGpuConfiguration.ParsePreference(args, Environment.GetEnvironmentVariable("BL2_GPU"));

        if (args.Any(arg => string.Equals(arg, "--gpu-info", StringComparison.OrdinalIgnoreCase)))
        {
            Console.WriteLine(LinuxGpuConfiguration.FormatDiagnosticReport(ActiveGpuProfile, ActiveGpuPreference));
            Console.WriteLine($"Display Server: {WaylandOverlayInterop.DetectDisplayServer()} (KDE Plasma: {WaylandOverlayInterop.IsKdePlasmaSession()})");
            Console.WriteLine($"Wayland Socket: {WaylandLayerShellSurface.ResolveWaylandSocketPath() ?? "<none>"}");
            return 0;
        }

        LinuxGpuConfiguration.ApplyEnvironmentPolicy(ActiveGpuProfile, ActiveGpuPreference);

        using IHost host = LinuxAppHost.BuildHost(args);
        ActiveHost = host;

        if (args.Any(arg => string.Equals(arg, "--dump-map", StringComparison.OrdinalIgnoreCase)))
        {
            return LinuxAppHost.RunDumpCommand(host);
        }

        string databaseDir = LinuxAppHost.LocateDatabaseDir();
        SqlMigrator migrator = host.Services.GetRequiredService<SqlMigrator>();
        migrator.MigrateAsync(databaseDir, CancellationToken.None).GetAwaiter().GetResult();

        ILocationProvider locationProvider = host.Services.GetRequiredService<ILocationProvider>();
        locationProvider.StartAsync(CancellationToken.None).GetAwaiter().GetResult();

        try
        {
            return BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);
        }
        finally
        {
            locationProvider.DisposeAsync().AsTask().GetAwaiter().GetResult();
            ActiveHost = null;
        }
    }

    public static AppBuilder BuildAvaloniaApp()
        => AppBuilder.Configure<App>()
            .UsePlatformDetect()
            .With(LinuxGpuConfiguration.BuildX11PlatformOptions(ActiveGpuProfile, ActiveGpuPreference))
            .LogToTrace();
}
