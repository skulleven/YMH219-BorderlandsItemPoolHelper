using System;
using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Themes.Fluent;
using BorderlandsItemPoolHelper.App.Linux.Chat;
using BorderlandsItemPoolHelper.App.Linux.Views;
using BorderlandsItemPoolHelper.App.Linux.Wayland;
using BorderlandsItemPoolHelper.Core;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace BorderlandsItemPoolHelper.App.Linux;

public sealed class App : Application
{
    public override void Initialize()
    {
        Styles.Add(new FluentTheme());
    }

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop
            && Program.ActiveHost is not null)
        {
            IServiceProvider services = Program.ActiveHost.Services;
            IDropRepository repository = services.GetRequiredService<IDropRepository>();
            ILocationProvider locationProvider = services.GetRequiredService<ILocationProvider>();
            LinuxOverlaySettingsStore overlaySettingsStore = services.GetRequiredService<LinuxOverlaySettingsStore>();
            LinuxApiKeyStore apiKeyStore = services.GetRequiredService<LinuxApiKeyStore>();
            LinuxChatService chatService = services.GetRequiredService<LinuxChatService>();
            ILoggerFactory loggerFactory = services.GetRequiredService<ILoggerFactory>();

            var overlayWindow = new OverlayWindow(
                repository,
                locationProvider,
                overlaySettingsStore,
                loggerFactory.CreateLogger<OverlayWindow>());

            var chatTabView = new ChatTabView(
                chatService,
                locationProvider,
                loggerFactory.CreateLogger<ChatTabView>());

            var settingsTabView = new SettingsTabView(
                apiKeyStore,
                chatService,
                overlaySettingsStore);

            settingsTabView.SettingsUpdated += (_, _) => chatTabView.RefreshHeader();

            var mainWindow = new MainWindow(
                repository,
                locationProvider,
                overlayWindow,
                overlaySettingsStore,
                chatTabView,
                settingsTabView,
                Program.ActiveGpuProfile,
                Program.ActiveGpuPreference,
                loggerFactory.CreateLogger<MainWindow>());

            overlayWindow.SetOverlayVisible(true);
            desktop.MainWindow = mainWindow;
            mainWindow.Closed += (_, _) =>
            {
                chatTabView.Detach();
                overlayWindow.CloseOverlay();
            };
        }

        base.OnFrameworkInitializationCompleted();
    }
}
