using System;
using System.Linq;
using System.Threading;
using Avalonia;
using BorderlandsItemPoolHelper.Core;
using BorderlandsItemPoolHelper.Data;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace BorderlandsItemPoolHelper.App.Linux;

public static class Program
{
    internal static IHost? ActiveHost { get; private set; }

    [STAThread]
    public static int Main(string[] args)
    {
        ArgumentNullException.ThrowIfNull(args);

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
            .LogToTrace();
}

