using System;
using System.IO;
using BorderlandsItemPoolHelper.App.Chat;
using BorderlandsItemPoolHelper.App.Main;
using BorderlandsItemPoolHelper.App.Overlay;
using BorderlandsItemPoolHelper.Core;
using BorderlandsItemPoolHelper.Data;
using BorderlandsItemPoolHelper.GameHook;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace BorderlandsItemPoolHelper.App;

public static class AppHost
{
    public const string ConnectionStringName = "Bl2";

    private const string FallbackEnvironmentVariable = "BL2_DB";

    private const string SchemaFileName = "001_schema.sql";

    private const string DatabaseFolderName = "database";

    private const string AppDataFolderName = "BorderlandsItemPoolHelper";

    private const string DatabaseFileName = "bl2helper.db";

    public static IHost BuildHost(string[] args)
    {
        ArgumentNullException.ThrowIfNull(args);

        HostApplicationBuilder builder = Host.CreateApplicationBuilder(args);

        builder.Configuration.AddJsonFile(
            Path.Combine(AppContext.BaseDirectory, "gamehook.json"),
            optional: true,
            reloadOnChange: true);

        builder.Services
            .AddOptions<GameHookOptions>()
            .Bind(builder.Configuration.GetSection(GameHookOptions.SectionName));

        builder.Services
            .AddOptions<GeminiChatOptions>()
            .Bind(builder.Configuration.GetSection(GeminiChatOptions.SectionName));

        string connectionString = ResolveConnectionString(builder.Configuration);

        builder.Services.AddSingleton(new SqliteConnectionFactory(connectionString));
        builder.Services.AddSingleton<SqlMigrator>();
        builder.Services.AddSingleton<IDropRepository, SqliteDropRepository>();
        builder.Services.AddSingleton<IProcessLocator, Win32ProcessLocator>();
        builder.Services.AddSingleton<ILocationProvider, MemoryLocationProvider>();
        builder.Services.AddSingleton<GeminiApiKeyStore>();
        builder.Services.AddSingleton<ChatGuardrails>();
        builder.Services.AddSingleton<LootContextRetriever>();
        builder.Services.AddSingleton<GeminiChatService>();
        builder.Services.AddSingleton<ChatTabControl>();
        builder.Services.AddSingleton<OverlaySettingsStore>();
        builder.Services.AddSingleton<SettingsTabControl>();
        builder.Services.AddSingleton<OverlayViewModel>();
        builder.Services.AddSingleton<OverlayForm>();
        builder.Services.AddSingleton<MainForm>();

        return builder.Build();
    }

    public static string LocateDatabaseDir()
    {
        string baseDir = AppContext.BaseDirectory;
        string direct = Path.Combine(baseDir, DatabaseFolderName);
        if (Directory.Exists(direct) && File.Exists(Path.Combine(direct, SchemaFileName)))
        {
            return direct;
        }

        DirectoryInfo? current = new DirectoryInfo(baseDir);
        while (current is not null)
        {
            string candidate = Path.Combine(current.FullName, DatabaseFolderName);
            if (Directory.Exists(candidate) && File.Exists(Path.Combine(candidate, SchemaFileName)))
            {
                return candidate;
            }

            current = current.Parent;
        }

        throw new DirectoryNotFoundException(
            $"Could not locate a '{DatabaseFolderName}' directory containing '{SchemaFileName}' starting from '{baseDir}'.");
    }

    private static string ResolveConnectionString(IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);

        string? configured = configuration.GetConnectionString(ConnectionStringName);
        if (!string.IsNullOrWhiteSpace(configured))
        {
            return configured;
        }

        string? fromEnvironment = Environment.GetEnvironmentVariable(FallbackEnvironmentVariable);
        if (!string.IsNullOrWhiteSpace(fromEnvironment))
        {
            return fromEnvironment;
        }

        string appData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        if (string.IsNullOrWhiteSpace(appData))
        {
            throw new InvalidOperationException(
                "Unable to resolve the LocalApplicationData folder for the default SQLite database location.");
        }

        string dir = Path.Combine(appData, AppDataFolderName);
        Directory.CreateDirectory(dir);
        string dbPath = Path.Combine(dir, DatabaseFileName);
        return $"Data Source={dbPath}";
    }
}
