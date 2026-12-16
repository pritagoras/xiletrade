using System;
using System.Windows;
using System.Windows.Input;
using Xiletrade.Library.ViewModels.Main.Result;

namespace Xiletrade.UI.WPF.Views;

public partial class SellerSearchView : ViewBase
{
    public SellerSearchView(ResultViewModel result, string account)
    {
        InitializeComponent();
        DataContext = new SellerSearchWindowModel(result, account);
        MouseLeftButtonDown += Window_DragMove;
        Closed += Window_Closed;
    }

    private void Close_Click(object sender, RoutedEventArgs e) => Close();

    private void Window_DragMove(object sender, MouseButtonEventArgs e)
    {
        if (e.ChangedButton is MouseButton.Left && e.ButtonState is MouseButtonState.Pressed)
        {
            try { DragMove(); }
            catch (InvalidOperationException) { }
        }
    }

    private void Window_Closed(object sender, EventArgs e)
    {
        MouseLeftButtonDown -= Window_DragMove;
        Closed -= Window_Closed;
        Content = null;
        DataContext = null;
    }
}

internal sealed class SellerSearchWindowModel(ResultViewModel result, string account)
{
    public ResultViewModel Result { get; } = result;
    public string Header { get; } = $"Listings from {account}";
}
