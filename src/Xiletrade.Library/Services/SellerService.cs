using System;
using System.Buffers;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Text.Json;
using System.Threading.Tasks;
using Xiletrade.Library.Models.Poe.Contract;
using Xiletrade.Library.Models.Poe.Domain;
using Xiletrade.Library.Services.Interface;
using Xiletrade.Library.Shared;
using Xiletrade.Library.Shared.Enum;

namespace Xiletrade.Library.Services;

/// <summary>Search of the listings of a seller.</summary>
public sealed record SellerSearch(string League, string Id, string[] Results, int Total);

/// <summary>Listing of a seller, as displayed.</summary>
public sealed record SellerListing(string Name, string Amount, CurrencyInfo Currency, SaleItem Item, string HideoutToken)
{
    public bool CanTravel => !string.IsNullOrEmpty(HideoutToken);
}

/// <summary>Items listed by a seller on the trade site.</summary>
public sealed class SellerService(DataManagerService dm, INetService net, PoeApiService api)
{
    public const int PageSize = 10;

    public async Task<SellerSearch> SearchAsync(string account, string league)
    {
        var body = await net.SendHTTPBytes(CreateQuery(account), Strings.Api.Trade + league, Client.Trade);
        var data = body.Length > 0 ? dm.Json.Deserialize<ResultData>(body) : null;
        if (string.IsNullOrEmpty(data?.Id))
        {
            throw new InvalidOperationException("poe trade no devolvió la búsqueda.");
        }
        return new(league, data.Id, data.Result ?? [], data.Total);
    }

    /// <summary>One page (one fetch request) of the listings, from the index given.</summary>
    public async Task<List<SellerListing>> FetchAsync(SellerSearch search, int begin)
    {
        var list = new List<SellerListing>();
        var count = Math.Min(PageSize, search.Results.Length - begin);
        if (count <= 0)
        {
            return list;
        }
        var wait = net.GetFetchWait(1, 0.9);
        if (wait > TimeSpan.Zero)
        {
            throw new InvalidOperationException("Límite de poe trade: probá de nuevo en " + Math.Ceiling(wait.TotalSeconds) + " s.");
        }
        var url = Strings.Api.Fetch + string.Join(',', search.Results, begin, count) + "?query=" + search.Id;
        var body = await net.SendHTTPBytes(ReadOnlyMemory<byte>.Empty, url, Client.Trade, isXml: true, GetPage(search));
        if (body.Length is 0)
        {
            return list;
        }
        var poe2 = dm.Config.Options.GameVersion is 1;
        var data = dm.Json.Deserialize<FetchData>(body, replace: true);
        foreach (var info in data?.Result ?? [])
        {
            if (info?.Item is null || info.Listing is null)
            {
                continue;
            }
            var price = info.Listing.Price;
            var priced = price?.Currency?.Length > 0 && price.Amount > 0;
            var name = string.IsNullOrEmpty(info.Item.Name) ? info.Item.TypeLine : info.Item.Name + ", " + info.Item.TypeLine;
            list.Add(new(name,
                priced ? price.Amount.ToString("0.##", CultureInfo.InvariantCulture) : "-",
                priced ? dm.GetCurrencyInfo(price.Currency.ReplaceCurrencyChars(), poe2) : null,
                new SaleItem(dm, info.Item), info.Listing.HideoutToken));
        }
        return list;
    }

    public Task<bool> TravelAsync(SellerSearch search, string hideoutToken) => api.TravelToHideoutAsync(hideoutToken, GetPage(search));

    /// <summary>Opens the trade site in the browser, on the search of the listings of the seller.</summary>
    public async Task OpenInBrowserAsync(string account, string league)
    {
        var search = await SearchAsync(account, league);
        Process.Start(new ProcessStartInfo { FileName = new Uri(GetPage(search)).AbsoluteUri, UseShellExecute = true });
    }

    private static string GetPage(SellerSearch search) => Strings.Api.GetSearchPage(search.League, search.Id);

    internal static byte[] CreateQuery(string account)
    {
        var buffer = new ArrayBufferWriter<byte>();
        using (var w = new Utf8JsonWriter(buffer))
        {
            w.WriteStartObject();
            w.WriteStartObject("query");
            w.WriteStartObject("status");
            w.WriteString("option", "any");
            w.WriteEndObject();
            w.WriteStartArray("stats");
            w.WriteStartObject();
            w.WriteString("type", "and");
            w.WriteStartArray("filters");
            w.WriteEndArray();
            w.WriteEndObject();
            w.WriteEndArray();
            w.WriteStartObject("filters");
            w.WriteStartObject("trade_filters");
            w.WriteStartObject("filters");
            w.WriteStartObject("account");
            w.WriteString("input", account);
            w.WriteEndObject();
            w.WriteEndObject();
            w.WriteEndObject();
            w.WriteEndObject();
            w.WriteEndObject();
            w.WriteStartObject("sort");
            w.WriteString("price", "asc");
            w.WriteEndObject();
            w.WriteEndObject();
        }
        return buffer.WrittenSpan.ToArray();
    }
}
