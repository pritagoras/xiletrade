using Microsoft.Extensions.DependencyInjection;
using System;
using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Input;
using Xiletrade.Library.Services;

namespace Xiletrade.UI.WPF.Views;

/// <summary>Items listed by a seller, over the game. One window : another seller replaces it.</summary>
public partial class SellerItemsWindow : Window
{
    private static SellerItemsWindow _current;

    private readonly SellerService _service = App.Services.GetRequiredService<SellerService>();
    private readonly ObservableCollection<SellerListing> _listings = [];
    private readonly string _account;
    private readonly string _league;
    private SellerSearch _search;
    private int _next;

    private SellerItemsWindow(string account, string league)
    {
        InitializeComponent();
        _account = account;
        _league = league;
        Title = "Items de " + account;
        Items.ItemsSource = _listings;
    }

    public static void Open(string account, string league)
    {
        _current?.Close();
        var window = new SellerItemsWindow(account, league);
        _current = window;
        window.Closed += (_, _) =>
        {
            if (ReferenceEquals(_current, window))
                _current = null;
        };
        window.Show();
        _ = window.LoadAsync();
    }

    private async System.Threading.Tasks.Task LoadAsync()
    {
        More.IsEnabled = false;
        Status.Text = "Cargando...";
        try
        {
            _search ??= await _service.SearchAsync(_account, _league);
            var page = await _service.FetchAsync(_search, _next);
            _next = Math.Min(_next + SellerService.PageSize, _search.Results.Length);
            foreach (var listing in page)
            {
                _listings.Add(listing);
            }
            Status.Text = _search.Results.Length is 0
                ? _account + " no tiene items publicados en " + _league + "."
                : _account + " · " + _league + " · " + _listings.Count + " de " + _search.Total + " items"
                    + (_search.Total > _search.Results.Length ? " (poe trade deja ver " + _search.Results.Length + ")" : "");
        }
        catch (Exception ex)
        {
            Status.Text = "Error: " + ex.Message;
        }
        More.IsEnabled = true;
        More.Content = _search is null ? "Reintentar" : "Cargar más";
        More.Visibility = _search is null || _next < _search.Results.Length ? Visibility.Visible : Visibility.Collapsed;
    }

    private void More_Click(object sender, RoutedEventArgs e) => _ = LoadAsync();

    private async void Travel_Click(object sender, RoutedEventArgs e)
    {
        if (_search is not null && sender is FrameworkElement { DataContext: SellerListing listing })
        {
            await _service.TravelAsync(_search, listing.HideoutToken);
        }
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (e.Key is Key.Escape)
            Close();
    }
}
