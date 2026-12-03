using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Styling;
using Avalonia.Themes.Fluent;
using CaseBattleHelper.Core;

namespace CaseBattleHelper.Linux;

public sealed class App : Application
{
    public override void Initialize()
    {
        Styles.Add(new FluentTheme());
        RequestedThemeVariant = ThemeVariant.Dark;
    }

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            var analyzer = new DropAnalyzer();
            var mainWindow = new MainWindow(analyzer);
            var webViewManager = new WebViewManager(
                onDropReceived: mainWindow.OnDrop,
                onStatusChanged: mainWindow.OnStatus,
                onLogMessage: mainWindow.OnLog);

            mainWindow.Opened += (_, _) => webViewManager.Attach();
            desktop.Exit += (_, _) => webViewManager.Dispose();
            desktop.MainWindow = mainWindow;
        }

        base.OnFrameworkInitializationCompleted();
    }
}
