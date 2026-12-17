using Microsoft.Extensions.DependencyInjection;
using System;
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

    private readonly HuntService _service = App.Services.GetRequiredService<HuntService>();

    private HuntWindow()
    {
        InitializeComponent();
        Category.ItemsSource = HuntService.Categories.Select(c => c.Label).ToArray();
        Category.SelectedIndex = 0;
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

    private static bool TryNumber(TextBox box, out double value)
        => double.TryParse(box.Text.Trim().Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out value) && value >= 0 && double.IsFinite(value);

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
        SearchButton.IsEnabled = false;
        Status.Text = "Consultando poe.ninja...";
        try
        {
            var list = await _service.LoadAsync(HuntService.Categories[Category.SelectedIndex].Types, league);
            var rows = HuntService.Pick(list.Items, min, max, (int)Math.Min(listings, int.MaxValue), 25, _random)
                .Select(c => new Row(c, list, discount)).ToArray();
            Items.ItemsSource = rows;
            Status.Text = rows.Length is 0
                ? "No hay nada con esos filtros. Ampliá el rango o bajá el mínimo de publicados."
                : league + " · 1 div = " + list.Rates.ExaltedPerDivine.ToString("0", CultureInfo.InvariantCulture)
                    + " ex · Los valores son de poe.ninja: tocá Verificar antes de comprar.";
        }
        catch (Exception ex)
        {
            Status.Text = "Error: " + ex.Message;
        }
        SearchButton.IsEnabled = true;
    }

    private Task Check_Run(Row row) => Run(async () =>
    {
        row.Check = "Verificando...";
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

        public Row(HuntCandidate item, HuntList list, double discount)
        {
            _item = item;
            _discount = discount;
            _market = item.Value;
            League = list.League;
            Rates = list.Rates;
        }

        public event PropertyChangedEventHandler PropertyChanged;

        public string League { get; }
        public HuntRates Rates { get; }
        public string Name => _item.Name;
        public string Detail => _item.BaseType + " · " + _item.Listings + " publicados";
        private double MaxDivine => _market * (1 - _discount / 100);
        public int MaxExalted => HuntService.MaxExalted(MaxDivine, Rates);
        public string Prices => "Vale " + Fmt(_market) + "  ·  comprar ≤ " + Fmt(MaxDivine) + "  ·  ganancia ~" + Fmt(_market - MaxDivine);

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
            if (check.Median is not double median)
            {
                Check = "⚪ Muy pocos vendedores (" + check.Sellers + "), no hay precio confiable.";
                return;
            }
            // the lower of the two prices : the profit is not promised on an old value
            _market = Math.Min(_item.Value, median);
            var icon = median < _item.Value * 0.8 ? "🔴 Bajó: " : "🟢 ";
            Check = icon + "mediana " + Fmt(median) + " (" + check.Sellers + " vendedores), el más barato " + Fmt(check.Cheapest ?? 0);
            PropertyChanged?.Invoke(this, new(nameof(Prices)));
        }

        private string Fmt(double divine) => divine >= 1
            ? divine.ToString("0.#", CultureInfo.InvariantCulture) + " div"
            : (divine * Rates.ExaltedPerDivine).ToString("0", CultureInfo.InvariantCulture) + " ex";
    }
}
