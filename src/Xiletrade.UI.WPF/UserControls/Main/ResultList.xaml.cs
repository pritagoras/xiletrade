using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Microsoft.Extensions.DependencyInjection;
using Xiletrade.Library.ViewModels.Main.Result;
using Xiletrade.UI.WPF.Views;

namespace Xiletrade.UI.WPF.UserControls.Main;

/// <summary>
/// Logique d'interaction pour ResultList.xaml
/// </summary>
public partial class ResultList : UserControl
{
    public ResultList()
    {
        InitializeComponent();
    }

    private async void Seller_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (sender is not TextBlock { DataContext: ResultListItemViewModel line }
            || string.IsNullOrWhiteSpace(line.Info?.Account))
        {
            return;
        }

        e.Handled = true;
        string account = line.Info.Account;
        try
        {
            var result = App.Services.GetRequiredService<ResultViewModel>();
            await result.SearchSellerAsync(account);
            var window = new SellerSearchView(result, account)
            {
                Owner = Application.Current.MainWindow
            };
            window.Show();
        }
        catch (Exception ex)
        {
            App.Services.GetRequiredService<Xiletrade.Library.Services.Interface.IMessageAdapterService>()
                .Show(ex.Message, "Seller search", Xiletrade.Library.Shared.Enum.MessageStatus.Error);
        }
    }

    // WPF keeps a tooltip open while the cursor moves towards it (safe area between the owner and the tooltip),
    // even outside the result list : the tooltip of a result is closed as soon as the cursor leaves the result.
    private void ResultItem_MouseLeave(object sender, MouseEventArgs e)
    {
        if (sender is FrameworkElement { ToolTip: ToolTip toolTip })
        {
            toolTip.IsOpen = false;
        }
    }
}
