using System.Windows;
using System.Windows.Input;

namespace FinancialLedger.Views;

public partial class MainWindow : Window
{
    public static readonly RoutedCommand FocusSearchCommand = new();

    public MainWindow()
    {
        InitializeComponent();

        CommandBindings.Add(new CommandBinding(FocusSearchCommand, (_, _) =>
        {
            GlobalSearchBox.Focus();
            GlobalSearchBox.SelectAll();
        }));
    }
}
