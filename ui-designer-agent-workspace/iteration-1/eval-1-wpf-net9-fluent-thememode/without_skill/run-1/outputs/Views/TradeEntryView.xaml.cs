using System.Windows.Controls;

namespace FinancialLedger.Views;

public partial class TradeEntryView : UserControl
{
    public TradeEntryView()
    {
        InitializeComponent();
    }

    public void FocusPrimaryInput()
    {
        InstrumentTextBox.Focus();
        InstrumentTextBox.SelectAll();
    }
}
