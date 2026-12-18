using FluentAssertions;
using Xiletrade.Library.Shared;

namespace Xiletrade.Test.CI.Live;

/// <summary>
/// Offline compatibility checks for game-specific endpoints. These tests intentionally do not
/// send requests to GGG or poe.ninja; they verify that each integration selects the correct route.
/// </summary>
public sealed class GameCompatibilityTests
{
    [Fact]
    public void Poe1_Uses_Trade_V1_Endpoints()
    {
        Strings.Api.GetTrade(0, poe2: false).Should().Be("https://www.pathofexile.com/api/trade/search/");
        Strings.Api.GetFetch(0, poe2: false).Should().Be("https://www.pathofexile.com/api/trade/fetch/");
        Strings.Api.GetExchange(0, poe2: false).Should().Be("https://www.pathofexile.com/api/trade/exchange/");
        Strings.Api.GetWhisper(0, poe2: false).Should().Be("https://www.pathofexile.com/api/trade/whisper");
        Strings.Api.GetUpdate(0, poe2: false).Should().Be("https://www.pathofexile.com/api/trade/data/");
        Strings.Api.GetLive(0, poe2: false).Should().Be("wss://www.pathofexile.com/api/trade/live/");
        Strings.Api.GetSearchPage("Standard", "abc123", poe2: false, gateway: 0)
            .Should().Be("https://www.pathofexile.com/trade/search/Standard/abc123");
    }

    [Fact]
    public void Poe2_Uses_Trade_V2_Endpoints_And_Poe2_Path()
    {
        Strings.Api.GetTrade(0, poe2: true).Should().Be("https://www.pathofexile.com/api/trade2/search/");
        Strings.Api.GetFetch(0, poe2: true).Should().Be("https://www.pathofexile.com/api/trade2/fetch/");
        Strings.Api.GetExchange(0, poe2: true).Should().Be("https://www.pathofexile.com/api/trade2/exchange/");
        Strings.Api.GetWhisper(0, poe2: true).Should().Be("https://www.pathofexile.com/api/trade2/whisper");
        Strings.Api.GetUpdate(0, poe2: true).Should().Be("https://www.pathofexile.com/api/trade2/data/");
        Strings.Api.GetLive(0, poe2: true).Should().Be("wss://www.pathofexile.com/api/trade2/live/poe2/");
        Strings.Api.GetSearchPage("Standard", "abc123", poe2: true, gateway: 0)
            .Should().Be("https://www.pathofexile.com/trade2/search/poe2/Standard/abc123");
    }

    [Fact]
    public void Regional_Gateway_Is_Kept_For_Both_Games()
    {
        Strings.Api.GetTrade(5, poe2: false).Should().StartWith("https://br.pathofexile.com/api/trade/search/");
        Strings.Api.GetTrade(5, poe2: true).Should().StartWith("https://br.pathofexile.com/api/trade2/search/");
        Strings.Api.GetWhisper(5, poe2: false).Should().Be("https://br.pathofexile.com/api/trade/whisper");
        Strings.Api.GetWhisper(5, poe2: true).Should().Be("https://br.pathofexile.com/api/trade2/whisper");
    }

    [Fact]
    public void Poe1_And_Poe2_Use_Separate_Economy_Sources()
    {
        Strings.Api.GetNinjaLeague(poe2: false).Should().Contain("/poe1/");
        Strings.Api.GetNinjaLeague(poe2: true).Should().Contain("/poe2/");
        Strings.Api.GetNinjaItem(poe2: false).Should().Contain("/poe1/");
        Strings.Api.GetNinjaItem(poe2: true).Should().Contain("/poe2/");
        Strings.Api.GetNinjaExchangeOverview(poe2: false).Should().Contain("/poe1/");
        Strings.Api.GetNinjaExchangeOverview(poe2: true).Should().Contain("/poe2/");
        Strings.Api.GetNinjaExchangeDetails(poe2: false).Should().Contain("/poe1/");
        Strings.Api.GetNinjaExchangeDetails(poe2: true).Should().Contain("/poe2/");
        Strings.Api.GetCurrencyExchange(poe2: false).Should().Be("https://api.pathofexile.com/currency-exchange");
        Strings.Api.GetCurrencyExchange(poe2: true).Should().Be("https://api.pathofexile.com/currency-exchange/poe2");
    }
}
