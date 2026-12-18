using Microsoft.Extensions.DependencyInjection;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using Xiletrade.Library.Services;
using Xiletrade.Library.ViewModels.Main;

namespace Xiletrade.UI.WPF.Views;

/// <summary>Items to buy under their market price : list from poe.ninja, check, search and live search on the trade site.</summary>
public partial class HuntWindow : Window
{
    private static HuntWindow _current;
    private static readonly Random _random = new();
    private readonly HashSet<string> _previousRoundNames = new(StringComparer.OrdinalIgnoreCase);

    private readonly HuntService _service = App.Services.GetRequiredService<HuntService>();
    private bool _categoriesPoe2;

    private HuntWindow()
    {
        InitializeComponent();
        RefreshCategories(_service.IsPoe2);
        ValueCurrency.SelectedIndex = 0;
        UpdateCurrencyLabels();
    }

    public static void Open()
    {
        if (_current is null)
        {
            _current = new HuntWindow();
            _current.Closed += (_, _) => _current = null;
        }
        _current.Show();
        _current.Activate();
    }

    private void RefreshCategories(bool isPoe2)
    {
        Category.ItemsSource = HuntService.GetCategories(isPoe2).Select(c => c.Label).ToArray();
        Category.SelectedIndex = 0;
        _categoriesPoe2 = isPoe2;
    }

    private static bool TryNumber(TextBox box, out double value)
        => double.TryParse(box.Text.Trim().Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out value) && value >= 0 && double.IsFinite(value);

    private void ValueCurrency_SelectionChanged(object sender, SelectionChangedEventArgs e)
        => UpdateCurrencyLabels();

    private void UpdateCurrencyLabels()
    {
        if (MinValueLabel is null || ValueCurrency is null)
        {
            return;
        }
        var isExalted = ValueCurrency.SelectedIndex is 1;
        var currency = isExalted ? "ex" : "div";
        MinValueLabel.Text = "Vale desde (" + currency + ")";
        MaxValueLabel.Text = "hasta (" + currency + ")";
        if (Items.ItemsSource is IEnumerable<Row> rows)
        {
            foreach (var row in rows)
            {
                row.SetCurrency(isExalted);
            }
        }
    }

    private async void Search_Click(object sender, RoutedEventArgs e)
    {
        if (!TryNumber(MinValue, out var min) || !TryNumber(MaxValue, out var max) || max < min
            || !TryNumber(Discount, out var discount) || discount <= 0 || discount >= 100
            || !TryNumber(MinListings, out var listings))
        {
            Status.Text = "Revisá los números: desde ≤ hasta, y el % entre 1 y 99.";
            return;
        }
        var form = App.Services.GetRequiredService<MainViewModel>().Form;
        if (form.LeagueIndex < 0)
        {
            Status.Text = "Elegí una liga en Xiletrade primero.";
            return;
        }
        var league = form.League[form.LeagueIndex];
        var isPoe2 = _service.IsPoe2;
        if (_categoriesPoe2 != isPoe2)
            RefreshCategories(isPoe2);
        var categories = HuntService.GetCategories(isPoe2);
        SearchButton.IsEnabled = false;
        Status.Text = "Preparando una nueva ronda desde poe.ninja...";
        try
        {
            var list = await _service.LoadAsync(categories[Category.SelectedIndex].Types, league);
            var isExalted = ValueCurrency.SelectedIndex is 1;
            var (minDivine, maxDivine) = HuntService.ToDivineRange(min, max, isExalted, list.Rates);
            var rows = HuntService.Pick(list.Items, minDivine, maxDivine, (int)Math.Min(listings, int.MaxValue), 25, _random, _previousRoundNames)
                .Select(c => new Row(c, list, discount, isExalted)).ToArray();
            Items.ItemsSource = rows;
            _previousRoundNames.UnionWith(rows.Select(r => r.Name));
            Status.Text = rows.Length is 0
                ? "No hay nada con esos filtros. Ampliá el rango o bajá el mínimo de publicados."
                : league + " · 1 div = " + list.Rates.ExaltedPerDivine.ToString("0", CultureInfo.InvariantCulture)
                    + " ex · Ronda de " + rows.Length + " ítems. El porcentaje es una señal heurística de tendencia y liquidez, no una probabilidad de ganancia. Verificá en Trade antes de comprar.";
        }
        catch (Exception ex)
        {
            Status.Text = "Error: " + ex.Message;
        }
        SearchButton.IsEnabled = true;
    }

    private Task Check_Run(Row row) => Run(async () =>
    {
        row.BeginCheck();
        var check = await _service.CheckAsync(row.Name, row.League, row.Rates, Instant.IsChecked == true);
        row.Apply(check);
    });

    private async void Check_Click(object sender, RoutedEventArgs e)
    {
        if (RowOf(sender) is { } row)
            await Check_Run(row);
    }

    private async void Browser_Click(object sender, RoutedEventArgs e)
    {
        if (RowOf(sender) is { } row)
            await Run(() => _service.OpenInBrowserAsync(row.Name, row.League, row.MaxExalted, Instant.IsChecked == true));
    }

    private async void Live_Click(object sender, RoutedEventArgs e)
    {
        if (RowOf(sender) is { } row)
            await Run(async () =>
            {
                if (await _service.StartLiveAsync(row.Name, row.League, row.MaxExalted, Instant.IsChecked == true))
                    Status.Text = "Live search abierto para " + row.Name + ". Lo ves en las pestañas de Ctrl+E.";
            });
    }

    private static Row RowOf(object sender) => (sender as FrameworkElement)?.DataContext as Row;

    // one request to poe trade at a time
    private async Task Run(Func<Task> action)
    {
        Items.IsEnabled = false;
        try
        {
            await action();
        }
        catch (Exception ex)
        {
            Status.Text = "Error: " + ex.Message;
        }
        Items.IsEnabled = true;
    }

    private sealed class Row : INotifyPropertyChanged
    {
        private readonly HuntCandidate _item;
        private readonly double _discount;
        private double _market;
        private string _check = string.Empty;
        private HuntCheck _lastCheck;
        private bool _isChecking;
        private bool _isExalted;

        public Row(HuntCandidate item, HuntList list, double discount, bool isExalted)
        {
            _item = item;
            _discount = discount;
            _market = item.Value;
            _isExalted = isExalted;
            League = list.League;
            Rates = list.Rates;
        }

        public event PropertyChangedEventHandler PropertyChanged;

        public string League { get; }
        public HuntRates Rates { get; }
        public string Name => _item.Name;
        public string Detail => (_item.Category ?? "Otros") + " · " + _item.BaseType + " · " + _item.Listings + " publicados"
            + (_item.Trend is double trend ? " · tendencia " + trend.ToString("+0.#;-0.#;0", CultureInfo.InvariantCulture) + "%" : " · sin tendencia");
        public string Score => "Atractivo: " + _item.Attractiveness + "%";
        private double MaxDivine => _market * (1 - _discount / 100);
        public int MaxExalted => HuntService.MaxExalted(MaxDivine, Rates);
        public string Prices => "Vale " + Fmt(_market) + "  ·  comprar ≤ " + Fmt(MaxDivine) + "  ·  ganancia ~" + Fmt(_market - MaxDivine);

        public void SetCurrency(bool isExalted)
        {
            _isExalted = isExalted;
            PropertyChanged?.Invoke(this, new(nameof(Prices)));
            if (!_isChecking && _lastCheck?.Median is not null)
            {
                Check = FormatCheck(_lastCheck);
            }
        }

        public void BeginCheck()
        {
            _isChecking = true;
            Check = "Verificando...";
        }

        public string Check
        {
            get => _check;
            set
            {
                _check = value;
                PropertyChanged?.Invoke(this, new(nameof(Check)));
            }
        }

        public void Apply(HuntCheck check)
        {
            _isChecking = false;
            _lastCheck = check;
            if (check.Median is not double median)
            {
                Check = "⚪ Muy pocos vendedores (" + check.Sellers + "), no hay precio confiable.";
                return;
            }
            // the lower of the two prices : the profit is not promised on an old value
            _market = Math.Min(_item.Value, median);
            Check = FormatCheck(check);
            PropertyChanged?.Invoke(this, new(nameof(Prices)));
        }

        private string FormatCheck(HuntCheck check)
        {
            var median = check.Median.Value;
            var icon = median < _item.Value * 0.8 ? "🔴 Bajó: " : "🟢 ";
            return icon + "mediana " + Fmt(median) + " (" + check.Sellers + " vendedores), el más barato " + Fmt(check.Cheapest ?? 0);
        }

        private string Fmt(double divine) => _isExalted
            ? (divine * Rates.ExaltedPerDivine).ToString("0.#", CultureInfo.InvariantCulture) + " ex"
            : divine.ToString("0.##", CultureInfo.InvariantCulture) + " div";
    }
}
