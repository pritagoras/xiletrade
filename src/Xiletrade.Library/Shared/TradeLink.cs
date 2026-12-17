using System;

namespace Xiletrade.Library.Shared;

/// <summary>Link of a search of the trade site : game, league and id of the search.</summary>
public sealed record TradeLink(bool IsPoe2, string League, string Id)
{
    /// <summary>Reads trade/search/{league}/{id} or trade2/search/poe2/{league}/{id}, with or without /live.</summary>
    public static bool TryParse(string text, out TradeLink link)
    {
        link = null;
        if (!Uri.TryCreate(text?.Trim(), UriKind.Absolute, out var uri) || uri.Scheme != Uri.UriSchemeHttps)
        {
            return false;
        }
        var host = uri.Host;
        if (host is not "pathofexile.com" and not "poe.kakaogames.com" and not "pathofexile.tw" and not "poe.game.qq.com"
            && !host.EndsWith(".pathofexile.com", StringComparison.Ordinal))
        {
            return false;
        }

        var parts = uri.AbsolutePath.Trim('/').Split('/');
        var count = parts.Length;
        if (count > 0 && parts[count - 1] is "live")
        {
            count--;
        }
        bool poe2;
        int leagueIndex;
        if (count is 5 && parts[0] is "trade2" && parts[1] is "search" && parts[2] is "poe2")
        {
            poe2 = true;
            leagueIndex = 3;
        }
        else if (count is 4 && parts[0] is "trade" && parts[1] is "search")
        {
            poe2 = false;
            leagueIndex = 2;
        }
        else
        {
            return false;
        }

        var league = Uri.UnescapeDataString(parts[leagueIndex]);
        var id = parts[leagueIndex + 1];
        if (league.Length is 0 || league.AsSpan().IndexOfAny("/\\?#%") >= 0 || league.Contains("..", StringComparison.Ordinal)
            || id.Length is 0)
        {
            return false;
        }
        foreach (var c in id)
        {
            if (!char.IsAsciiLetterOrDigit(c) && c is not '-' and not '_')
            {
                return false;
            }
        }
        link = new(poe2, league, id);
        return true;
    }
}
