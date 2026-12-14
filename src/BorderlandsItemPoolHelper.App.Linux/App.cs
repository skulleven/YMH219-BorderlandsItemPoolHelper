using System;
using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Themes.Fluent;
using BorderlandsItemPoolHelper.App.Linux.Views;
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
            ILoggerFactory loggerFactory = services.GetRequiredService<ILoggerFactory>();

            var overlayWindow = new OverlayWindow(
                repository,
                locationProvider,
                loggerFactory.CreateLogger<OverlayWindow>());

            var mainWindow = new MainWindow(
                repository,
                locationProvider,
                overlayWindow,
                Program.ActiveGpuProfile,
                Program.ActiveGpuPreference,
                loggerFactory.CreateLogger<MainWindow>());

            overlayWindow.SetOverlayVisible(true);
            desktop.MainWindow = mainWindow;
            mainWindow.Closed += (_, _) => overlayWindow.CloseOverlay();
        }

        base.OnFrameworkInitializationCompleted();
    }
}
