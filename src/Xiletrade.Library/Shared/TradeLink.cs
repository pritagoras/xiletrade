using System;
using System.IO;
using System.IO.Compression;

namespace Xiletrade.Library.Shared;

/// <summary>Link of a search of the trade site : game, league and id of the search.</summary>
public sealed record TradeLink(bool IsPoe2, string League, string Id)
{
    private const int MaxCompressedQueryBytes = 1024 * 1024;
    private const int MaxDecodedQueryBytes = 1024 * 1024;
    private const int MaxEncodedIdLength = (MaxCompressedQueryBytes + 2) / 3 * 4;

    /// <summary>Reads PoE 1 trade/search/{league}/{id}, PoE 2 trade2/search/poe2/{league}/{id}, or pathofexile2.com/trade/search/poe2/{league}/{id}, with or without /live.</summary>
    public static bool TryParse(string text, out TradeLink link)
    {
        link = null;
        if (!Uri.TryCreate(text?.Trim(), UriKind.Absolute, out var uri) || uri.Scheme != Uri.UriSchemeHttps)
        {
            return false;
        }
        var host = uri.Host;
        var isPoe2TradeHost = host.Equals("pathofexile2.com", StringComparison.OrdinalIgnoreCase)
            || host.Equals("www.pathofexile2.com", StringComparison.OrdinalIgnoreCase);
        if (host is not "pathofexile.com" and not "poe.kakaogames.com" and not "pathofexile.tw" and not "poe.game.qq.com"
            && !host.EndsWith(".pathofexile.com", StringComparison.Ordinal)
            && !isPoe2TradeHost)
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
        else if (count is 5 && isPoe2TradeHost && parts[0] is "trade"
            && parts[1] is "search" && parts[2] is "poe2")
        {
            poe2 = true;
            leagueIndex = 3;
        }
        else if (count is 4 && !isPoe2TradeHost && parts[0] is "trade" && parts[1] is "search")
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

    /// <summary>Decodes a gzip/base64url PoE 2 trade search id, false for older or invalid ids.</summary>
    internal static bool TryDecodeQuery(string id, out byte[] query)
    {
        query = null;
        if (id is null || id.Length < 4 || id.Length > MaxEncodedIdLength
            || !id.StartsWith("H4sI", StringComparison.Ordinal) || id.Length % 4 is 1)
        {
            return false;
        }

        var base64 = id.Replace('-', '+').Replace('_', '/');
        base64 += new string('=', (4 - base64.Length % 4) % 4);
        byte[] compressed;
        try
        {
            compressed = Convert.FromBase64String(base64);
        }
        catch (FormatException)
        {
            return false;
        }
        if (compressed.Length is 0 or > MaxCompressedQueryBytes)
        {
            return false;
        }

        try
        {
            using var source = new MemoryStream(compressed, writable: false);
            using var gzip = new GZipStream(source, CompressionMode.Decompress);
            using var destination = new MemoryStream();
            var buffer = new byte[8192];
            int read;
            while ((read = gzip.Read(buffer, 0, buffer.Length)) > 0)
            {
                if (destination.Length + read > MaxDecodedQueryBytes)
                {
                    return false;
                }
                destination.Write(buffer, 0, read);
            }
            query = destination.ToArray();
            return query.Length > 0;
        }
        catch (InvalidDataException)
        {
            query = null;
            return false;
        }
        catch (IOException)
        {
            query = null;
            return false;
        }
        catch (ArgumentException)
        {
            query = null;
            return false;
        }
    }
}
