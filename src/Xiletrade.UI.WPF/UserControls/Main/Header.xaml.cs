using System.Windows.Controls;
using Xiletrade.UI.WPF.Views;

namespace Xiletrade.UI.WPF.UserControls.Main
{
    /// <summary>
    /// Logique d'interaction pour Header.xaml
    /// </summary>
    public partial class Header : UserControl
    {
        public Header()
        {
            InitializeComponent();
        }

        private void btnHunt_Click(object sender, System.Windows.RoutedEventArgs e)
            => HuntWindow.Open();
    }
}
