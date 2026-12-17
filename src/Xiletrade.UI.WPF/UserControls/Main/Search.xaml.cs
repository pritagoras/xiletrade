using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace Xiletrade.UI.WPF.UserControls.Main;

/// <summary>
/// Logique d'interaction pour Search.xaml
/// </summary>
public partial class Search : UserControl
{
    public Search()
    {
        InitializeComponent();
        PreviewMouseLeftButtonDown += ClearFocusOnClickOutside;
    }

    // a click outside the field having the focus removes it (stat fields, search field, min / max) :
    // the event is not handled, the control clicked or the move of the window still get it
    private void ClearFocusOnClickOutside(object sender, MouseButtonEventArgs e)
    {
        if (Keyboard.FocusedElement is TextBox textBox && !textBox.IsMouseOver)
        {
            Keyboard.ClearFocus();
        }
    }

    private void Hunt_Click(object sender, System.Windows.RoutedEventArgs e) => Xiletrade.UI.WPF.Views.HuntWindow.Open();

    private async void PasteLink_Click(object sender, System.Windows.RoutedEventArgs e)
    {
        string text = null;
        try
        {
            text = System.Windows.Clipboard.GetText();
        }
        catch (System.Runtime.InteropServices.COMException)
        {
            // clipboard held by another program : told as an empty link
        }
        var live = (Xiletrade.Library.Services.LiveSearchService)App.Services.GetService(typeof(Xiletrade.Library.Services.LiveSearchService));
        await live.StartFromLinkAsync(text);
    }
}
