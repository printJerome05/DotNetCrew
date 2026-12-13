using System.Windows;
using FinancialLedger.Services;
using FinancialLedger.ViewModels;
using FinancialLedger.Views;

namespace FinancialLedger;

public partial class App : Application
{
    public ThemeService ThemeService { get; } = new();

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        ThemeService.Initialize(this);

        var shellVm = new MainShellViewModel(ThemeService);
        var mainWindow = new MainWindow
        {
            DataContext = shellVm
        };

        MainWindow = mainWindow;
        mainWindow.Show();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        ThemeService.Dispose();
        base.OnExit(e);
    }
}
