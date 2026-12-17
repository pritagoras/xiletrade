using Microsoft.Extensions.DependencyInjection;
using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Xiletrade.Library.Services;
using Xiletrade.Library.Shared;
using Xiletrade.Library.ViewModels.Main;
using Xiletrade.UI.WPF.Views;

namespace Xiletrade.UI.WPF.Util;

/// <summary>
/// Makes the name of a seller clickable : left click lists his items, right click opens them in the browser.
/// </summary>
public static class SellerLink
{
    public static readonly DependencyProperty AccountProperty = DependencyProperty.RegisterAttached(
        "Account", typeof(string), typeof(SellerLink), new PropertyMetadata(null, OnAccountChanged));

    /// <summary>Page of the search of the listing (league), null : league of the main window.</summary>
    public static readonly DependencyProperty SearchPageProperty = DependencyProperty.RegisterAttached(
        "SearchPage", typeof(string), typeof(SellerLink), new PropertyMetadata(null));

    public static string GetAccount(DependencyObject o) => (string)o.GetValue(AccountProperty);
    public static void SetAccount(DependencyObject o, string value) => o.SetValue(AccountProperty, value);
    public static string GetSearchPage(DependencyObject o) => (string)o.GetValue(SearchPageProperty);
    public static void SetSearchPage(DependencyObject o, string value) => o.SetValue(SearchPageProperty, value);

    private static void OnAccountChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is not TextBlock text)
            return;

        // recycled rows change of account : attached once
        text.MouseLeftButtonDown -= OnDown;
        text.MouseRightButtonDown -= OnDown;
        text.MouseLeftButtonUp -= OnLeftUp;
        text.MouseRightButtonUp -= OnRightUp;
        if (string.IsNullOrEmpty(e.NewValue as string))
            return;

        text.MouseLeftButtonDown += OnDown;
        text.MouseRightButtonDown += OnDown;
        text.MouseLeftButtonUp += OnLeftUp;
        text.MouseRightButtonUp += OnRightUp;
        text.Cursor = Cursors.Hand;
    }

    private static void OnDown(object sender, MouseButtonEventArgs e) => e.Handled = true;

    private static void OnLeftUp(object sender, MouseButtonEventArgs e)
    {
        e.Handled = true;
        if (TryGet(sender, out var account, out var league))
        {
            SellerItemsWindow.Open(account, league);
        }
    }

    private static async void OnRightUp(object sender, MouseButtonEventArgs e)
    {
        e.Handled = true;
        if (!TryGet(sender, out var account, out var league))
            return;

        try
        {
            await App.Services.GetRequiredService<SellerService>().OpenInBrowserAsync(account, league);
        }
        catch (Exception ex)
        {
            MessageBox.Show("No pude abrir los items de " + account + ":\n" + ex.Message, "Xiletrade");
        }
    }

    private static bool TryGet(object sender, out string account, out string league)
    {
        var element = (DependencyObject)sender;
        account = GetAccount(element);
        if (TradeLink.TryParse(GetSearchPage(element), out var link))
        {
            league = link.League;
        }
        else
        {
            var form = App.Services.GetRequiredService<MainViewModel>().Form;
            league = form.LeagueIndex >= 0 ? form.League[form.LeagueIndex] : null;
        }
        return !string.IsNullOrEmpty(account) && !string.IsNullOrEmpty(league);
    }
}
