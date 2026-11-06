using System;
using System.IO;
using BorderlandsItemPoolHelper.App.Main;
using BorderlandsItemPoolHelper.App.Overlay;
using BorderlandsItemPoolHelper.Core;
using BorderlandsItemPoolHelper.Data;
using BorderlandsItemPoolHelper.GameHook;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Npgsql;

namespace BorderlandsItemPoolHelper.App;

public static class AppHost
{
    public const string ConnectionStringName = "Bl2";

    private const string DefaultConnectionString =
        "Host=localhost;Port=5432;Database=bl2helper;Username=bl2helper";

    private const string FallbackEnvironmentVariable = "BL2_PG";

    public static IHost BuildHost(string[] args)
    {
        ArgumentNullException.ThrowIfNull(args);

        HostApplicationBuilder builder = Host.CreateApplicationBuilder(args);

        string gameHookConfigPath = Path.Combine(AppContext.BaseDirectory, "gamehook.json");
        builder.Configuration.AddJsonFile(gameHookConfigPath, optional: true, reloadOnChange: true);

        builder.Services
            .AddOptions<GameHookOptions>()
            .Bind(builder.Configuration.GetSection(GameHookOptions.SectionName));

        string connectionString = ResolveConnectionString(builder.Configuration);

        builder.Services.AddSingleton(_ => NpgsqlDataSource.Create(connectionString));
        builder.Services.AddSingleton<SqlMigrator>();
        builder.Services.AddSingleton<IDropRepository, PgDropRepository>();
        builder.Services.AddSingleton<IProcessLocator, Win32ProcessLocator>();
        builder.Services.AddSingleton<ILocationProvider, MemoryLocationProvider>();
        builder.Services.AddSingleton<OverlayViewModel>();
        builder.Services.AddSingleton<OverlayForm>();
        builder.Services.AddSingleton<MainForm>();

        return builder.Build();
    }

    public static string LocateDatabaseDir()
    {
        string baseDir = AppContext.BaseDirectory;
        string direct = Path.Combine(baseDir, "database");
        if (Directory.Exists(direct) && File.Exists(Path.Combine(direct, "001_schema.sql")))
        {
            return direct;
        }

        DirectoryInfo? current = new DirectoryInfo(baseDir);
        while (current is not null)
        {
            string candidate = Path.Combine(current.FullName, "database");
            if (Directory.Exists(candidate) && File.Exists(Path.Combine(candidate, "001_schema.sql")))
            {
                return candidate;
            }

            current = current.Parent;
        }

        throw new DirectoryNotFoundException(
            $"Could not locate a 'database' directory containing '001_schema.sql' starting from '{baseDir}'.");
    }

    private static string ResolveConnectionString(IConfiguration configuration)
    {
        string? fromConfig = configuration.GetConnectionString(ConnectionStringName);
        if (!string.IsNullOrWhiteSpace(fromConfig))
        {
            return fromConfig;
        }

        string? fromEnvironment = Environment.GetEnvironmentVariable(FallbackEnvironmentVariable);
        if (!string.IsNullOrWhiteSpace(fromEnvironment))
        {
            return fromEnvironment;
        }

        return DefaultConnectionString;
    }
}

