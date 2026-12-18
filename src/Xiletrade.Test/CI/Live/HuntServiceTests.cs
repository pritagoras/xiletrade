using System.Collections.Generic;
using System.Text.Json;
using FluentAssertions;
using Xiletrade.Library.Models.Ninja.Contract;
using Xiletrade.Library.Models.Ninja.Contract.Exchange;
using Xiletrade.Library.Services;

namespace Xiletrade.Test.CI.Live;

public sealed class HuntServiceTests
{
    [Fact]
    public void Rates_From_Divine_Primary()
    {
        var rates = HuntRates.From(new NinjaCore { Primary = "divine", Rates = new() { Exalted = 200, Chaos = 20 } });
        rates.ToDivine(100, "exalted").Should().BeApproximately(0.5, 1e-9);
        rates.ToDivine(10, "chaos").Should().BeApproximately(0.5, 1e-9);
        rates.ToDivine(3, "divine").Should().Be(3);
        rates.ToDivine(3, "mirror").Should().BeNull();
    }

    [Fact]
    public void Rates_From_Exalted_Primary()
    {
        var rates = HuntRates.From(new NinjaCore { Primary = "exalted", Rates = new() { Divine = 0.005, Chaos = 0.1 } });
        rates.ExaltedPerDivine.Should().BeApproximately(200, 1e-6);
        rates.ChaosPerDivine.Should().BeApproximately(20, 1e-6);
    }

    [Fact]
    public void Poe1_Rates_From_Stash_Currency_Overview()
    {
        var rates = HuntRates.From(new NinjaCurrencyContract
        {
            Lines =
            [
                new() { Name = "Divine Orb", Id = "divine-orb", ChaosPrice = 180 },
                new() { Name = "Exalted Orb", Id = "exalted-orb", ChaosPrice = 90 }
            ]
        });

        rates.Should().NotBeNull();
        rates.ExaltedPerDivine.Should().BeApproximately(2, 1e-9);
        rates.ChaosPerDivine.Should().BeApproximately(180, 1e-9);
        rates.ToDivine(360, "chaos").Should().BeApproximately(2, 1e-9);
    }

    [Fact]
    public void Rates_Without_Data()
    {
        HuntRates.From(null).Should().BeNull();
        HuntRates.From(new NinjaCore { Primary = "divine" }).Should().BeNull();
    }

    [Fact]
    public void Median_Needs_Three_Sellers()
    {
        HuntService.Median([1, 2]).Should().BeNull();
        HuntService.Median([9, 1, 5]).Should().Be(5);
        HuntService.Median([1, 4, 6, 100]).Should().Be(5);
    }

    [Fact]
    public void Pick_Respects_Value_And_Listings()
    {
        HuntCandidate[] items = [new("a", "", 0.5, 50), new("b", "", 5, 50), new("c", "", 5, 2), new("d", "", 30, 50)];
        HuntService.Pick(items, 1, 20, 10, 25, new Random(1)).Select(i => i.Name).Should().Equal("b");
    }

    [Fact]
    public void Attractiveness_Uses_Trend_And_Liquidity_As_A_Heuristic()
    {
        HuntService.Attractiveness(20, 100).Should().BeGreaterThan(HuntService.Attractiveness(-10, 100));
        HuntService.Attractiveness(20, 100).Should().Be(100);
        HuntService.Attractiveness(null, 0).Should().BeInRange(0, 100);
    }

    [Fact]
    public void Pick_Prioritizes_Unseen_Items_And_Samples_Across_Categories()
    {
        HuntCandidate[] items =
        [
            new("a", "", 5, 30, 5, "weapon"),
            new("b", "", 5, 30, 5, "armour"),
            new("c", "", 5, 30, 5, "jewel"),
            new("d", "", 5, 30, 5, "accessory"),
        ];

        var picked = HuntService.Pick(items, 1, 20, 0, 3, new Random(4), new HashSet<string> { "a" });

        picked.Should().HaveCount(3);
        picked.Select(i => i.Name).Should().NotContain("a");
        picked.Select(i => i.Category).Distinct().Should().HaveCount(3);
    }

    [Fact]
    public void Query_Has_Name_Price_Cap_And_No_Corrupted()
    {
        using var doc = JsonDocument.Parse(HuntService.CreateQuery("Test \"Item\"", 140, instantOnly: true));
        var query = doc.RootElement.GetProperty("query");
        query.GetProperty("name").GetString().Should().Be("Test \"Item\"");
        query.GetProperty("status").GetProperty("option").GetString().Should().Be("securable");
        var filters = query.GetProperty("filters");
        filters.GetProperty("misc_filters").GetProperty("filters").GetProperty("corrupted").GetProperty("option").GetString().Should().Be("false");
        var price = filters.GetProperty("trade_filters").GetProperty("filters").GetProperty("price");
        price.GetProperty("option").GetString().Should().Be("exalted");
        price.GetProperty("max").GetInt32().Should().Be(140);
    }

    [Fact]
    public void Query_Without_Cap_Has_No_Price()
    {
        using var doc = JsonDocument.Parse(HuntService.CreateQuery("x", null, instantOnly: false));
        doc.RootElement.GetProperty("query").GetProperty("filters").TryGetProperty("trade_filters", out _).Should().BeFalse();
    }

    [Fact]
    public void Max_Price_In_Exalted()
    {
        HuntService.MaxExalted(3.5, new HuntRates(200, 20)).Should().Be(700);
        HuntService.MaxExalted(0.001, new HuntRates(200, 20)).Should().Be(1);
    }

    [Fact]
    public void Range_In_Divines_Stays_In_Divines()
    {
        HuntService.ToDivineRange(1, 12, isExalted: false, rates: new HuntRates(200, 20))
            .Should().Be((1d, 12d));
    }

    [Fact]
    public void Range_In_Exalted_Is_Converted_To_Divines()
    {
        HuntService.ToDivineRange(50, 300, isExalted: true, rates: new HuntRates(200, 20))
            .Should().Be((0.25d, 1.5d));
    }
}
