using System;
using System.Buffers;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using Xiletrade.Library.Models.Application.Notification;
using Xiletrade.Library.Models.Ninja.Contract;
using Xiletrade.Library.Models.Ninja.Contract;
using Xiletrade.Library.Models.Ninja.Contract.Exchange;
using Xiletrade.Library.Models.Poe.Contract;
using Xiletrade.Library.Services.Interface;
using Xiletrade.Library.Shared;
using Xiletrade.Library.Shared.Enum;

namespace Xiletrade.Library.Services;

/// <summary>Exchange rates of poe.ninja, for one divine.</summary>
public sealed record HuntRates(double ExaltedPerDivine, double ChaosPerDivine)
{
    internal static HuntRates From(NinjaCore core)
    {
        double ex = core?.Rates?.Exalted ?? 0, chaos = core?.Rates?.Chaos ?? 0, div = core?.Rates?.Divine ?? 0;
        return core?.Primary switch
        {
            "divine" when ex > 0 => new(ex, chaos),
            "exalted" when div > 0 => new(1 / div, chaos / div),
            "chaos" when div > 0 && ex > 0 => new(ex / div, 1 / div),
            _ => null
        };
    }

    /// <summary>PoE 1 rates from poe.ninja's stash currency overview, both quoted in chaos.</summary>
    internal static HuntRates From(NinjaCurrencyContract contract)
    {
        var divine = contract?.Lines?.FirstOrDefault(x =>
            string.Equals(x.Name, "Divine Orb", StringComparison.OrdinalIgnoreCase)
            || string.Equals(x.Id, "divine-orb", StringComparison.OrdinalIgnoreCase))?.ChaosPrice ?? 0;
        var exalted = contract?.Lines?.FirstOrDefault(x =>
            string.Equals(x.Name, "Exalted Orb", StringComparison.OrdinalIgnoreCase)
            || string.Equals(x.Id, "exalted-orb", StringComparison.OrdinalIgnoreCase))?.ChaosPrice ?? 0;
        return divine > 0 && exalted > 0 ? new(divine / exalted, divine) : null;
    }

    /// <summary>Value in divines, null for a currency which can not be converted.</summary>
    internal double? ToDivine(double amount, string currency) => currency switch
    {
        "divine" => amount,
        "exalted" when ExaltedPerDivine > 0 => amount / ExaltedPerDivine,
        "chaos" when ChaosPerDivine > 0 => amount / ChaosPerDivine,
        _ => null
    };
}

/// <summary>Unique item of poe.ninja, value in divines.</summary>
public sealed record HuntCandidate(string Name, string BaseType, double Value, int Listings, double? Trend = null, string Category = null)
{
    /// <summary>Heuristic signal from price momentum and market liquidity; not a profit probability.</summary>
    public int Attractiveness => HuntService.Attractiveness(Trend, Listings);
}

public sealed record HuntList(string League, HuntRates Rates, List<HuntCandidate> Items);

/// <summary>Price of an item on the trade site : median of its cheapest sellers.</summary>
public sealed record HuntCheck(double? Median, double? Cheapest, int Sellers, int Total);

/// <summary>Search of items to buy under their market price and resell.</summary>
public sealed class HuntService(DataManagerService dm, INetService net, LiveSearchService live, INotificationService notif)
{
    public const int MinSellers = 3;

    /// <summary>Label and poe.ninja types of the categories.</summary>
    public static IReadOnlyList<(string Label, string[] Types)> Categories { get; } =
    [
        ("Todas", ["UniqueWeapons", "UniqueArmours", "UniqueAccessories", "UniqueFlasks", "UniqueCharms", "UniqueJewels", "UniqueTablets", "UniqueSanctumRelics"]),
        ("Armas", ["UniqueWeapons"]),
        ("Armaduras", ["UniqueArmours"]),
        ("Anillos, amuletos y cinturones", ["UniqueAccessories"]),
        ("Joyas", ["UniqueJewels"]),
        ("Flasks", ["UniqueFlasks"]),
        ("Charms", ["UniqueCharms"]),
        ("Tablets", ["UniqueTablets"]),
        ("Relics", ["UniqueSanctumRelics"]),
    ];

    private readonly Dictionary<string, (DateTime At, NinjaItemTwoContract Data)> _cache = new(StringComparer.Ordinal);
    private readonly Dictionary<string, (DateTime At, NinjaItemContract Data)> _cacheOne = new(StringComparer.Ordinal);
    private (DateTime At, HuntRates Rates)? _ratesOne;
    public bool IsPoe2 => dm.Config.Options.GameVersion is 1;

    private static readonly IReadOnlyList<(string Label, string[] Types)> Poe1Categories =
    [
        ("Todas", ["UniqueWeapon", "UniqueArmour", "UniqueAccessory", "UniqueFlask", "UniqueJewel", "ForbiddenJewel", "UniqueTincture", "UniqueRelic", "ClusterJewel", "UniqueMap"]),
        ("Armas", ["UniqueWeapon"]),
        ("Armaduras", ["UniqueArmour"]),
        ("Anillos, amuletos y cinturones", ["UniqueAccessory"]),
        ("Joyas", ["UniqueJewel", "ForbiddenJewel", "ClusterJewel"]),
        ("Flasks", ["UniqueFlask"]),
        ("Tinctures", ["UniqueTincture"]),
        ("Reliquias", ["UniqueRelic"]),
        ("Mapas únicos", ["UniqueMap"])
    ];

    public static IReadOnlyList<(string Label, string[] Types)> GetCategories(bool isPoe2)
        => isPoe2 ? Categories : Poe1Categories;

    public async Task<HuntList> LoadAsync(string[] types, string league)
    {
        var items = new List<HuntCandidate>();
        HuntRates rates;
        if (IsPoe2)
        {
            rates = null;
            foreach (var type in types)
            {
                var url = Strings.Api.NinjaItem + league.Replace(" ", "+") + "&type=" + type;
                if (!_cache.TryGetValue(url, out var entry) || DateTime.UtcNow - entry.At > TimeSpan.FromMinutes(10))
                {
                    var body = await net.SendHTTPBytes(url, Client.Ninja);
                    var data = body.Length > 0 ? dm.Json.Deserialize<NinjaItemTwoContract>(body) : null;
                    if (data is null) continue;
                    _cache[url] = entry = (DateTime.UtcNow, data);
                }
                var typeRates = HuntRates.From(entry.Data.Core);
                if (typeRates is null) continue;
                rates ??= typeRates;
                foreach (var line in entry.Data.Line ?? [])
                {
                    var value = typeRates.ToDivine(line.PrimaryValue, entry.Data.Core.Primary);
                    if (!line.Corrupted && value is > 0 && !string.IsNullOrEmpty(line.Name))
                        items.Add(new(line.Name, line.BaseType, value.Value, line.ListingCount, line.Sparkline?.TotalChange, line.Category ?? type));
                }
            }
        }
        else
        {
            rates = await LoadPoe1RatesAsync(league);
            foreach (var type in types)
            {
                var url = Strings.Api.NinjaItem + league.Replace(" ", "+") + "&type=" + type;
                if (!_cacheOne.TryGetValue(url, out var entry) || DateTime.UtcNow - entry.At > TimeSpan.FromMinutes(10))
                {
                    var body = await net.SendHTTPBytes(url, Client.Ninja);
                    var data = body.Length > 0 ? dm.Json.Deserialize<NinjaItemContract>(body) : null;
                    if (data is null) continue;
                    _cacheOne[url] = entry = (DateTime.UtcNow, data);
                }
                foreach (var line in entry.Data.Lines ?? [])
                {
                    var value = line.DivinePrice > 0 ? line.DivinePrice : rates.ToDivine(line.ChaosPrice, "chaos");
                    if (!line.Corrupted && value is > 0 && !string.IsNullOrEmpty(line.Name))
                        items.Add(new(line.Name, line.BaseType, value.Value, line.ListingCount, line.SparkLine?.TotalChange, type));
                }
            }
        }

        if (rates is null)
            throw new InvalidOperationException("poe.ninja no tiene precios para " + league + ". Fijate qué liga tenés elegida en Xiletrade.");
        return new(league, rates, items);
    }

    private async Task<HuntRates> LoadPoe1RatesAsync(string league)
    {
        if (_ratesOne is { } cached && DateTime.UtcNow - cached.At <= TimeSpan.FromMinutes(10))
            return cached.Rates;

        var url = Strings.Api.NinjaCurrencyOverviewOne + league.Replace(" ", "+") + "&type=Currency";
        var body = await net.SendHTTPBytes(url, Client.Ninja);
        var data = body.Length > 0 ? dm.Json.Deserialize<NinjaCurrencyContract>(body) : null;
        var rates = HuntRates.From(data);
        if (rates is not null)
            _ratesOne = (DateTime.UtcNow, rates);
        return rates;
    }

    /// <summary>0-100 market signal based on recent price change and listing liquidity.</summary>
    public static int Attractiveness(double? trend, int listings)
    {
        // poe.ninja totalChange is a percentage. Missing trend is neutral, not treated as growth.
        double trendScore = trend is double change
            ? Math.Clamp((change + 20d) / 40d, 0d, 1d)
            : 0.5d;
        double liquidityScore = Math.Clamp(Math.Log10(Math.Max(0, listings) + 1d) / 2d, 0d, 1d);
        return (int)Math.Round(70d * trendScore + 30d * liquidityScore);
    }

    public static List<HuntCandidate> Pick(IEnumerable<HuntCandidate> items, double min, double max, int minListings, int count, Random random, ISet<string> previousRound = null)
    {
        var pool = items.Where(i => i.Value >= min && i.Value <= max && i.Listings >= minListings)
            .DistinctBy(i => i.Name).ToArray();
        var freshPool = previousRound is { Count: > 0 }
            ? pool.Where(i => !previousRound.Contains(i.Name)).ToArray()
            : pool;
        var sampled = SampleAcrossCategories(freshPool, count, random);
        if (sampled.Count < count)
        {
            var selected = sampled.Select(i => i.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
            sampled.AddRange(SampleAcrossCategories(pool.Where(i => !selected.Contains(i.Name)).ToArray(), count - sampled.Count, random));
        }
        return [.. sampled.OrderByDescending(i => i.Attractiveness)];
    }

    private static List<HuntCandidate> SampleAcrossCategories(HuntCandidate[] pool, int count, Random random)
    {
        random.Shuffle(pool);
        var groups = pool.GroupBy(i => i.Category ?? string.Empty)
            .Select(g => g.ToArray()).ToArray();
        random.Shuffle(groups);
        var sampled = new List<HuntCandidate>(Math.Min(count, pool.Length));
        for (int index = 0; sampled.Count < count; index++)
        {
            bool added = false;
            foreach (var group in groups)
            {
                if (index < group.Length && sampled.Count < count)
                {
                    sampled.Add(group[index]);
                    added = true;
                }
            }
            if (!added) break;
        }
        return sampled;
    }

    internal static double? Median(IReadOnlyList<double> values)
    {
        if (values.Count < MinSellers)
        {
            return null;
        }
        var sorted = values.Order().ToArray();
        var mid = sorted.Length / 2;
        return sorted.Length % 2 is 1 ? sorted[mid] : (sorted[mid - 1] + sorted[mid]) / 2;
    }

    /// <summary>Json of the search of a unique, up to a price in exalted orbs (null : any price).</summary>
    internal static byte[] CreateQuery(string name, int? maxExalted, bool instantOnly)
    {
        var buffer = new ArrayBufferWriter<byte>();
        using (var w = new Utf8JsonWriter(buffer))
        {
            w.WriteStartObject();
            w.WriteStartObject("query");
            w.WriteStartObject("status");
            w.WriteString("option", instantOnly ? "securable" : "any");
            w.WriteEndObject();
            w.WriteString("name", name);
            w.WriteStartArray("stats");
            w.WriteStartObject();
            w.WriteString("type", "and");
            w.WriteStartArray("filters");
            w.WriteEndArray();
            w.WriteEndObject();
            w.WriteEndArray();
            w.WriteStartObject("filters");
            w.WriteStartObject("misc_filters");
            w.WriteStartObject("filters");
            w.WriteStartObject("corrupted");
            w.WriteString("option", "false");
            w.WriteEndObject();
            w.WriteEndObject();
            w.WriteEndObject();
            if (maxExalted is int max)
            {
                w.WriteStartObject("trade_filters");
                w.WriteStartObject("filters");
                w.WriteStartObject("price");
                w.WriteString("option", "exalted");
                w.WriteNumber("max", max);
                w.WriteEndObject();
                w.WriteEndObject();
                w.WriteEndObject();
            }
            w.WriteEndObject();
            w.WriteEndObject();
            w.WriteStartObject("sort");
            w.WriteString("price", "asc");
            w.WriteEndObject();
            w.WriteEndObject();
        }
        return buffer.WrittenSpan.ToArray();
    }

    public static int MaxExalted(double maxDivine, HuntRates rates)
        => Math.Max(1, (int)Math.Floor(maxDivine * rates.ExaltedPerDivine));

    /// <summary>Converts a user-entered hunt range to the divines used by candidates.</summary>
    public static (double Min, double Max) ToDivineRange(double min, double max, bool isExalted, HuntRates rates)
    {
        if (!isExalted)
        {
            return (min, max);
        }
        if (rates is null || rates.ExaltedPerDivine <= 0)
        {
            throw new InvalidOperationException("No se puede convertir el rango a exalteds sin una tasa válida.");
        }
        return (min / rates.ExaltedPerDivine, max / rates.ExaltedPerDivine);
    }

    private async Task<ResultData> SearchAsync(string name, string league, int? maxExalted, bool instantOnly)
    {
        var body = await net.SendHTTPBytes(CreateQuery(name, maxExalted, instantOnly), Strings.Api.Trade + league, Client.Trade);
        var data = body.Length > 0 ? dm.Json.Deserialize<ResultData>(body) : null;
        return string.IsNullOrEmpty(data?.Id) ? throw new InvalidOperationException("poe trade no devolvió la búsqueda.") : data;
    }

    /// <summary>Compares the cheapest listings of the item on the trade site (one search, one fetch).</summary>
    public async Task<HuntCheck> CheckAsync(string name, string league, HuntRates rates, bool instantOnly)
    {
        var wait = net.GetFetchWait(1, 0.8);
        if (wait > TimeSpan.Zero)
        {
            throw new InvalidOperationException("Límite de poe trade: probá de nuevo en " + Math.Ceiling(wait.TotalSeconds) + " s.");
        }
        var search = await SearchAsync(name, league, null, instantOnly);
        var ids = (search.Result ?? []).Take(10).ToArray();
        if (ids.Length is 0)
        {
            return new(null, null, 0, search.Total);
        }
        var url = Strings.Api.Fetch + string.Join(',', ids) + "?query=" + search.Id;
        var body = await net.SendHTTPBytes(ReadOnlyMemory<byte>.Empty, url, Client.Trade, isXml: true, Strings.Api.GetSearchPage(league, search.Id));
        var data = body.Length > 0 ? dm.Json.Deserialize<FetchData>(body, replace: true) : null;
        // one price by seller : an account listing the same item many times does not make the market
        var bySeller = new Dictionary<string, double>(StringComparer.Ordinal);
        foreach (var info in data?.Result ?? [])
        {
            var price = info?.Listing?.Price;
            var account = info?.Listing?.Account?.Name;
            if (price is null || price.Amount <= 0 || string.IsNullOrEmpty(account))
            {
                continue;
            }
            if (rates.ToDivine(price.Amount, price.Currency) is double value)
            {
                bySeller.TryAdd(account, value);
            }
        }
        var prices = bySeller.Values.ToArray();
        return new(Median(prices), prices.Length > 0 ? prices.Min() : null, prices.Length, search.Total);
    }

    public async Task OpenInBrowserAsync(string name, string league, int maxExalted, bool instantOnly)
    {
        var search = await SearchAsync(name, league, maxExalted, instantOnly);
        var page = new Uri(Strings.Api.GetSearchPage(league, search.Id)).AbsoluteUri;
        Process.Start(new ProcessStartInfo { FileName = page, UseShellExecute = true });
    }

    public async Task<bool> StartLiveAsync(string name, string league, int maxExalted, bool instantOnly)
    {
        if (live.GetSessions().Length >= LiveSearchService.MaxSessions)
        {
            notif.Show(new ToastNotification("Caza", "Ya hay " + LiveSearchService.MaxSessions + " live searches abiertos, pará uno primero.", NotificationStatus.Warning));
            return false;
        }
        var label = "Caza: " + name + " ≤ " + maxExalted.ToString(CultureInfo.InvariantCulture) + " ex";
        return await live.StartAsync(CreateQuery(name, maxExalted, instantOnly), league, label, null);
    }
}
