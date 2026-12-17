using System;
using System.Globalization;
using System.Windows;
using System.Windows.Data;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Xiletrade.Library.Models.Poe.Domain;
using Xiletrade.Library.Shared;

namespace Xiletrade.UI.WPF.Util.Converters;

public sealed class ImageSourceConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        if (value is null)
        {
            return null;
        }
        
        Uri uri = null;
        bool isLocal = false;

        if (value is Uri u)
            uri = u;
        else if (value is CurrencyInfo curInfo)
        {
            // local assets (chaos, exalted, divine) are already loaded images : nothing to download
            if (TryGetLocalImage(curInfo, out ImageSource local))
            {
                return local;
            }
            value = curInfo.Uri;
        }
        if (uri is null && value is string s && s.StartsWith("/gen/image/"))
            uri = new Uri("https://web.poecdn.com" + s);

        if (uri is null)
        {
           return value; 
        }

        var bmp = new BitmapImage();

        bmp.BeginInit();
        bmp.UriSource = uri;
        bmp.CacheOption = BitmapCacheOption.OnLoad;
        bmp.CreateOptions = isLocal ? BitmapCreateOptions.None 
            : BitmapCreateOptions.IgnoreImageCache;
        bmp.EndInit();

        if (bmp.CanFreeze)
            bmp.Freeze();

        return bmp;
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
    {
        throw new NotImplementedException();
    }

    private static bool TryGetLocalImage(CurrencyInfo curInfo, out ImageSource image)
    {
        image = null;

        var isChaos = curInfo.Name is Strings.TradeCurrency.Chaos;
        var isExalt = curInfo.Name is Strings.TradeCurrency.Exalted;
        var isDivine = curInfo.Name is Strings.TradeCurrency.Divine;

        if (!(isChaos || isExalt || isDivine))
        {
            return false;
        }

        var key = isChaos ? curInfo.IsPoe2 ? "ImgChaosPoe2" : "ImgChaos"
            : isExalt ? curInfo.IsPoe2 ? "ImgExaltPoe2" : "ImgExalt"
            : curInfo.IsPoe2 ? "ImgDivinePoe2" : "ImgDivine";

        image = Application.Current?.TryFindResource(key) as ImageSource;
        return image is not null;
    }
}
