using System;
using System.Threading;
using System.Windows.Forms;
using BorderlandsItemPoolHelper.App.Diagnostics;
using BorderlandsItemPoolHelper.App.Main;
using BorderlandsItemPoolHelper.App.Overlay;
using BorderlandsItemPoolHelper.App.Theme;
using BorderlandsItemPoolHelper.Core;
using BorderlandsItemPoolHelper.Data;
using BorderlandsItemPoolHelper.GameHook;
using DevExpress.XtraEditors;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace BorderlandsItemPoolHelper.App;

#pragma warning disable CA1848
public static class Program
{
    [STAThread]
    public static int Main(string[] args)
    {
        ArgumentNullException.ThrowIfNull(args);

        ApplicationConfiguration.Initialize();
        BorderlandsTheme.ConfigureGlobalScrollbars();

        using IHost host = AppHost.BuildHost(args);

        if (DumpCommand.IsRequested(args))
        {
            IProcessLocator locator = host.Services.GetRequiredService<IProcessLocator>();
            GameHookOptions options = host.Services.GetRequiredService<IOptions<GameHookOptions>>().Value;
            return DumpCommand.Execute(locator, options, Console.Out);
        }

        int migrationResult = RunMigrations(host);
        if (migrationResult != 0)
        {
            return migrationResult;
        }

        return RunApplication(host);
    }

    private static int RunMigrations(IHost host)
    {
        SqlMigrator migrator = host.Services.GetRequiredService<SqlMigrator>();
        try
        {
            string databaseDir = AppHost.LocateDatabaseDir();
            migrator.MigrateAsync(databaseDir, CancellationToken.None).GetAwaiter().GetResult();
            return 0;
        }
        catch (Exception ex)
        {
            ILoggerFactory loggerFactory = host.Services.GetRequiredService<ILoggerFactory>();
            ILogger logger = loggerFactory.CreateLogger("BorderlandsItemPoolHelper.App.Program");
            logger.LogError(ex, "Database initialization failed.");
            XtraMessageBox.Show(
                $"Database initialization failed:\n{ex.Message}",
                "Borderlands 2 Item Pool Helper — Database Error",
                MessageBoxButtons.OK,
                MessageBoxIcon.Error);
            return 2;
        }
    }

    private static int RunApplication(IHost host)
    {
        ILocationProvider locationProvider = host.Services.GetRequiredService<ILocationProvider>();
        OverlayForm overlayForm = host.Services.GetRequiredService<OverlayForm>();
        MainForm mainForm = host.Services.GetRequiredService<MainForm>();

        locationProvider.StartAsync(CancellationToken.None).GetAwaiter().GetResult();
        try
        {
            overlayForm.Show();
            Application.Run(mainForm);
        }
        finally
        {
            locationProvider.DisposeAsync().AsTask().GetAwaiter().GetResult();
        }

        return 0;
    }
}
#pragma warning restore CA1848

