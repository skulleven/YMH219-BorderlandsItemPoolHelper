using System;
using System.IO;
using BorderlandsItemPoolHelper.App.Linux.Chat;
using BorderlandsItemPoolHelper.App.Linux.Wayland;
using BorderlandsItemPoolHelper.Core;
using BorderlandsItemPoolHelper.Data;
using BorderlandsItemPoolHelper.GameHook;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace BorderlandsItemPoolHelper.App.Linux;

public static class LinuxAppHost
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
        builder.Services.AddSingleton<IProcessLocator, LinuxProtonProcessLocator>();
        builder.Services.AddSingleton<ILocationProvider, MemoryLocationProvider>();
        builder.Services.AddSingleton<LinuxOverlaySettingsStore>();
        builder.Services.AddSingleton<LinuxApiKeyStore>();
        builder.Services.AddSingleton<ChatGuardrails>();
        builder.Services.AddSingleton<LootContextRetriever>();
        builder.Services.AddSingleton<LinuxChatService>();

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

    public static int RunDumpCommand(IHost host)
    {
        ArgumentNullException.ThrowIfNull(host);

        IProcessLocator locator = host.Services.GetRequiredService<IProcessLocator>();
        GameHookOptions options = host.Services.GetRequiredService<IOptions<GameHookOptions>>().Value;

        using IProcessMemory? memory = locator.TryAttach(options.ProcessName);
        if (memory is null)
        {
            Console.Error.WriteLine(
                $"Proton process '{options.ProcessName}' not found. Ensure Borderlands 2 is running via Proton (not the native Linux build).");
            return 1;
        }

        Console.WriteLine(
            $"Attached to Proton '{options.ProcessName}' (Base=0x{(ulong)memory.MainModuleBase:X}, Size=0x{memory.MainModuleSize:X}).");

        var walker = new Ue3ObjectWalker(memory, options);
        Console.WriteLine($"GObjects = 0x{(ulong)walker.GObjectsAddress:X}");
        Console.WriteLine($"GNames   = 0x{(ulong)walker.GNamesAddress:X}");

        string? mapCode = walker.FindPersistentMapCode();
        Console.WriteLine($"MapCode  = {mapCode ?? "<none>"}");
        return mapCode is null ? 2 : 0;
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
            string home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            appData = Path.Combine(home, ".local", "share");
        }

        string dir = Path.Combine(appData, AppDataFolderName);
        Directory.CreateDirectory(dir);
        string dbPath = Path.Combine(dir, DatabaseFileName);
        return $"Data Source={dbPath}";
    }
}

