using System.Collections.ObjectModel;
using System.ComponentModel.DataAnnotations;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FinancialLedger.Services;

namespace FinancialLedger.ViewModels;

public enum TradeSide
{
    Buy,
    Sell
}

public enum SettlementStatus
{
    Settled,
    Pending,
    Flagged
}

public sealed record LedgerEntryItem(
    string TradeId,
    DateTime ExecutedAt,
    string Account,
    string Instrument,
    TradeSide Side,
    decimal Quantity,
    decimal Price,
    decimal NetAmount,
    decimal RealizedPnl,
    string Counterparty,
    DateOnly SettlementDate,
    SettlementStatus Status)
{
    public string SideLabel => Side == TradeSide.Buy ? "▲ BUY" : "▼ SELL";
    public bool IsBuy => Side == TradeSide.Buy;
    public bool IsPositivePnl => RealizedPnl >= 0;
    public string PnlPrefix => RealizedPnl > 0 ? "+" : string.Empty;
    public string StatusLabel => Status switch
    {
        SettlementStatus.Settled => "● Settled",
        SettlementStatus.Pending => "◷ Pending",
        _ => "▲ Flagged"
    };
}

public sealed partial class MainShellViewModel : ObservableObject
{
    private readonly ThemeService _themeService;

    [ObservableProperty]
    private bool _isNavExpanded = true;

    [ObservableProperty]
    private bool _isTradeDrawerOpen = true;

    [ObservableProperty]
    private string _activeSection = "Ledger";

    [ObservableProperty]
    private string _selectedBook = "EQ-GLOBAL-01";

    [ObservableProperty]
    private string _searchQuery = string.Empty;

    [ObservableProperty]
    private AppThemePreference _selectedTheme;

    [ObservableProperty]
    private DataDensityMode _selectedDensity;

    [ObservableProperty]
    private string _statusAnnouncement = "Ledger synchronized. Ready for trade entry.";

    [ObservableProperty]
    private LedgerEntryItem? _selectedLedgerEntry;

    public ObservableCollection<string> AvailableBooks { get; } =
    [
        "EQ-GLOBAL-01",
        "FX-TREASURY-02",
        "FI-CREDIT-04"
    ];

    public ObservableCollection<AppThemePreference> ThemeOptions { get; } =
    [
        AppThemePreference.System,
        AppThemePreference.Light,
        AppThemePreference.Dark
    ];

    public ObservableCollection<DataDensityMode> DensityOptions { get; } =
    [
        DataDensityMode.Compact,
        DataDensityMode.Standard
    ];

    public ObservableCollection<LedgerEntryItem> LedgerEntries { get; } = [];

    public TradeEntryViewModel TradeEntry { get; }

    public decimal NetExposure => LedgerEntries.Sum(x => x.IsBuy ? x.NetAmount : -x.NetAmount);
    public decimal RealizedPnlTotal => LedgerEntries.Sum(x => x.RealizedPnl);
    public int PendingCount => LedgerEntries.Count(x => x.Status == SettlementStatus.Pending);
    public int FlaggedCount => LedgerEntries.Count(x => x.Status == SettlementStatus.Flagged);

    public MainShellViewModel(ThemeService themeService)
    {
        _themeService = themeService;
        _selectedTheme = themeService.CurrentPreference;
        _selectedDensity = themeService.CurrentDensity;

        TradeEntry = new TradeEntryViewModel(OnTradeSubmitted);
        SeedSampleLedger();
    }

    partial void OnSelectedThemeChanged(AppThemePreference value)
    {
        _themeService.SetTheme(value);
        StatusAnnouncement = $"Theme switched to {value}.";
    }

    partial void OnSelectedDensityChanged(DataDensityMode value)
    {
        _themeService.SetDensity(value);
        StatusAnnouncement = $"Display density switched to {value}.";
    }

    [RelayCommand]
    private void ToggleNavigation() => IsNavExpanded = !IsNavExpanded;

    [RelayCommand]
    private void ToggleTradeDrawer()
    {
        IsTradeDrawerOpen = !IsTradeDrawerOpen;
        StatusAnnouncement = IsTradeDrawerOpen ? "Trade entry panel opened." : "Trade entry panel collapsed.";
    }

    [RelayCommand]
    private void CycleTheme()
    {
        _themeService.CycleTheme();
        SelectedTheme = _themeService.CurrentPreference;
    }

    [RelayCommand]
    private void OpenNewTrade()
    {
        IsTradeDrawerOpen = true;
        TradeEntry.ResetCommand.Execute(null);
        StatusAnnouncement = "New trade ticket ready.";
    }

    private void OnTradeSubmitted(LedgerEntryItem entry)
    {
        LedgerEntries.Insert(0, entry);
        SelectedLedgerEntry = entry;
        OnPropertyChanged(nameof(NetExposure));
        OnPropertyChanged(nameof(RealizedPnlTotal));
        OnPropertyChanged(nameof(PendingCount));
        OnPropertyChanged(nameof(FlaggedCount));
        StatusAnnouncement = $"Trade {entry.TradeId} ({entry.Side} {entry.Quantity:N0} {entry.Instrument}) booked.";
    }

    private void SeedSampleLedger()
    {
        var today = DateTime.Now;
        var settle = DateOnly.FromDateTime(today.AddDays(1));
        LedgerEntries.Add(new LedgerEntryItem("TRD-90418", today.AddMinutes(-4), "EQ-GLOBAL-01", "MSFT", TradeSide.Buy, 1200m, 442.85m, 531420.00m, 4820.50m, "JPM-CLEARING", settle, SettlementStatus.Settled));
        LedgerEntries.Add(new LedgerEntryItem("TRD-90417", today.AddMinutes(-11), "EQ-GLOBAL-01", "AAPL", TradeSide.Sell, 850m, 228.40m, 194140.00m, -1145.20m, "GS-PRIME", settle, SettlementStatus.Pending));
        LedgerEntries.Add(new LedgerEntryItem("TRD-90416", today.AddMinutes(-24), "FX-TREASURY-02", "EUR/USD", TradeSide.Buy, 500000m, 1.0842m, 542100.00m, 2310.00m, "CITI-FX", settle, SettlementStatus.Settled));
        LedgerEntries.Add(new LedgerEntryItem("TRD-90415", today.AddMinutes(-39), "FI-CREDIT-04", "US10Y", TradeSide.Sell, 250m, 99.125m, 247812.50m, 915.75m, "BAML-RATES", settle.AddDays(1), SettlementStatus.Flagged));
    }
}

public sealed partial class TradeEntryViewModel : ObservableValidator
{
    private readonly Action<LedgerEntryItem> _onTradeBooked;
    private int _sequence = 90419;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsBuy))]
    [NotifyPropertyChangedFor(nameof(IsSell))]
    [NotifyPropertyChangedFor(nameof(SubmitButtonText))]
    private TradeSide _side = TradeSide.Buy;

    [ObservableProperty]
    [NotifyDataErrorInfo]
    [Required(ErrorMessage = "Account / Book is required.")]
    private string _account = "EQ-GLOBAL-01";

    [ObservableProperty]
    [NotifyDataErrorInfo]
    [Required(ErrorMessage = "Instrument ticker is required.")]
    [MinLength(2, ErrorMessage = "Enter a valid ticker symbol (min 2 chars).")]
    private string _instrument = "NVDA";

    [ObservableProperty]
    [NotifyDataErrorInfo]
    [Required(ErrorMessage = "Order type is required.")]
    private string _orderType = "Limit";

    [ObservableProperty]
    [NotifyDataErrorInfo]
    [Range(typeof(decimal), "0.0001", "100000000", ErrorMessage = "Quantity must be greater than 0.")]
    [NotifyPropertyChangedFor(nameof(GrossNotional))]
    [NotifyPropertyChangedFor(nameof(EstimatedFees))]
    [NotifyPropertyChangedFor(nameof(NetSettlementAmount))]
    private decimal _quantity = 500m;

    [ObservableProperty]
    [NotifyDataErrorInfo]
    [Range(typeof(decimal), "0.0001", "10000000", ErrorMessage = "Execution price must be greater than 0.")]
    [NotifyPropertyChangedFor(nameof(GrossNotional))]
    [NotifyPropertyChangedFor(nameof(EstimatedFees))]
    [NotifyPropertyChangedFor(nameof(NetSettlementAmount))]
    private decimal _price = 136.45m;

    [ObservableProperty]
    private string _currency = "USD";

    [ObservableProperty]
    [NotifyDataErrorInfo]
    [Required(ErrorMessage = "Counterparty is required.")]
    private string _counterparty = "GS-PRIME";

    [ObservableProperty]
    private DateTime _settlementDate = DateTime.Today.AddDays(1);

    [ObservableProperty]
    private string _referenceNotes = string.Empty;

    [ObservableProperty]
    private string _validationBanner = string.Empty;

    [ObservableProperty]
    private string _confirmationBanner = string.Empty;

    public ObservableCollection<string> OrderTypes { get; } = ["Market", "Limit", "Block", "Settlement Adjustment"];
    public ObservableCollection<string> Currencies { get; } = ["USD", "EUR", "GBP", "JPY", "CHF"];
    public ObservableCollection<string> Counterparties { get; } = ["GS-PRIME", "JPM-CLEARING", "CITI-FX", "BAML-RATES", "MS-EXEC"];

    public bool IsBuy
    {
        get => Side == TradeSide.Buy;
        set { if (value) Side = TradeSide.Buy; }
    }

    public bool IsSell
    {
        get => Side == TradeSide.Sell;
        set { if (value) Side = TradeSide.Sell; }
    }

    public decimal GrossNotional => Math.Round(Quantity * Price, 2);
    public decimal EstimatedFees => Math.Round(GrossNotional * 0.00015m, 2);
    public decimal NetSettlementAmount => Side == TradeSide.Buy
        ? GrossNotional + EstimatedFees
        : GrossNotional - EstimatedFees;

    public string SubmitButtonText => Side == TradeSide.Buy
        ? "Book Buy Trade (Ctrl+Enter)"
        : "Book Sell Trade (Ctrl+Enter)";

    public TradeEntryViewModel(Action<LedgerEntryItem> onTradeBooked)
    {
        _onTradeBooked = onTradeBooked;
    }

    [RelayCommand]
    private void SubmitTrade()
    {
        ConfirmationBanner = string.Empty;
        ValidateAllProperties();

        if (HasErrors)
        {
            var firstError = GetErrors().FirstOrDefault()?.ErrorMessage ?? "Please resolve highlighted validation errors.";
            ValidationBanner = $"Cannot book trade: {firstError}";
            return;
        }

        ValidationBanner = string.Empty;
        var tradeId = $"TRD-{_sequence++}";
        var booked = new LedgerEntryItem(
            TradeId: tradeId,
            ExecutedAt: DateTime.Now,
            Account: Account.Trim().ToUpperInvariant(),
            Instrument: Instrument.Trim().ToUpperInvariant(),
            Side: Side,
            Quantity: Quantity,
            Price: Price,
            NetAmount: NetSettlementAmount,
            RealizedPnl: 0m,
            Counterparty: Counterparty,
            SettlementDate: DateOnly.FromDateTime(SettlementDate),
            Status: SettlementStatus.Pending);

        _onTradeBooked(booked);
        ConfirmationBanner = $"Booked {tradeId}: {Side} {Quantity:N0} {booked.Instrument} @ {Price:N2} {Currency}";
    }

    [RelayCommand]
    private void StageDraft()
    {
        ValidationBanner = string.Empty;
        ConfirmationBanner = $"Draft staged for {Instrument.ToUpperInvariant()} ({Side} {Quantity:N0}).";
    }

    [RelayCommand]
    private void Reset()
    {
        ClearErrors();
        Instrument = string.Empty;
        Quantity = 0m;
        Price = 0m;
        ReferenceNotes = string.Empty;
        ValidationBanner = string.Empty;
        ConfirmationBanner = string.Empty;
    }
}
