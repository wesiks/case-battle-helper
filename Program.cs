using System;
using System.Windows.Forms;
using CaseBattleHelper.Core;
using CaseBattleHelper.UI;

namespace CaseBattleHelper;

internal static class Program
{
    [STAThread]
    private static void Main()
    {

        Application.SetHighDpiMode(HighDpiMode.SystemAware);
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);

        var analyzer = new DropAnalyzer();
        var mainForm = new MainForm(analyzer);

        using var webViewManager = new WebViewManager(
            onDropReceived: mainForm.OnDrop,
            onStatusChanged: mainForm.OnStatus,
            onLogMessage: mainForm.OnLog);

        mainForm.Shown += (_, _) =>
        {
            webViewManager.Attach(mainForm);
        };

        try
        {
            Application.Run(mainForm);
        }
        finally
        {
            webViewManager.Dispose();
        }
    }
}
