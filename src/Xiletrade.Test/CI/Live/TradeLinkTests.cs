using System.Text;
using FluentAssertions;
using Xiletrade.Library.Services;
using Xiletrade.Library.Shared;

namespace Xiletrade.Test.CI.Live;

public sealed class TradeLinkTests
{
    [Theory]
    [InlineData("https://www.pathofexile.com/trade2/search/poe2/Standard/aB3xYz", true, "Standard", "aB3xYz")]
    [InlineData("https://www.pathofexile.com/trade2/search/poe2/Standard/aB3xYz/live", true, "Standard", "aB3xYz")]
    [InlineData("  https://pathofexile.com/trade2/search/poe2/Fate%20of%20the%20Vaal/abc123/?x=1  ", true, "Fate of the Vaal", "abc123")]
    [InlineData("https://es.pathofexile.com/trade2/search/poe2/HC%20Standard/abc", true, "HC Standard", "abc")]
    [InlineData("https://www.pathofexile.com/trade/search/Standard/abc", false, "Standard", "abc")]
    [InlineData("https://www.pathofexile.com/trade2/search/poe2/Standard/ab_c-9/live", true, "Standard", "ab_c-9")]
    [InlineData("https://www.pathofexile.com/trade2/search/poe2/Conquerors%20of%20Wraeclast/H4sIAAAAAAAACk2NQQqDMBREr1JmHUqrFSQn6KoXKCK_5gsfogbzFYvk7iXtos5qmOHN7IhKukTYHVNQmUZY0Eri6eUZyUB5HmDxoNjxqKf7FBjmS0XY5w59B87M6GDQi1eef4U4WPAWvHSi5wy0dVFXZXmrLzBYyS-cbwcZYYsqGTiJ-dXB9uQjpyY1h8kdOpPj9hAcbJil-89dDQbaYK9FyvoAnuI6GeYAAAA", true, "Conquerors of Wraeclast", "H4sIAAAAAAAACk2NQQqDMBREr1JmHUqrFSQn6KoXKCK_5gsfogbzFYvk7iXtos5qmOHN7IhKukTYHVNQmUZY0Eri6eUZyUB5HmDxoNjxqKf7FBjmS0XY5w59B87M6GDQi1eef4U4WPAWvHSi5wy0dVFXZXmrLzBYyS-cbwcZYYsqGTiJ-dXB9uQjpyY1h8kdOpPj9hAcbJil-89dDQbaYK9FyvoAnuI6GeYAAAA")]
    [InlineData("https://pathofexile2.com/trade/search/poe2/Conquerors%20of%20Wraeclast/H4sIAAAAAAAACo2Q0WrDMAxFf2XcZzMSJwuuP2N9HKVosbIJPCfYzlgJ_veRlUFCO9ibhHSPdO-ClCnPCXbBOGUZAywS93OkV88oCvkyMSyeOTgJbw_HTMMA9SNLsC_L7wIFB4VBfOZ4HYiDBX9NXnrJj6vgrI3pDl1bVRoKn-RnXg9_SIDtqqLgJK13HexAPnFRdymt1l1tDk1jbihP_4bUuq2b2jTVDaO-wziV08bc1fR502_KSFHyZRdopMgoZU0zkvtLOEXpeafr32lMKLt_cpy5lPINeqV9hbkBAAA", true, "Conquerors of Wraeclast", "H4sIAAAAAAAACo2Q0WrDMAxFf2XcZzMSJwuuP2N9HKVosbIJPCfYzlgJ_veRlUFCO9ibhHSPdO-ClCnPCXbBOGUZAywS93OkV88oCvkyMSyeOTgJbw_HTMMA9SNLsC_L7wIFB4VBfOZ4HYiDBX9NXnrJj6vgrI3pDl1bVRoKn-RnXg9_SIDtqqLgJK13HexAPnFRdymt1l1tDk1jbihP_4bUuq2b2jTVDaO-wziV08bc1fR502_KSFHyZRdopMgoZU0zkvtLOEXpeafr32lMKLt_cpy5lPINeqV9hbkBAAA")]
    [InlineData("https://www.pathofexile2.com/trade/search/poe2/Conquerors%20of%20Wraeclast/H4sIAAAAAAAACo2Q0WrDMAxFf2XcZzMSJwuuP2N9HKVosbIJPCfYzlgJ_veRlUFCO9ibhHSPdO-ClCnPCXbBOGUZAywS93OkV88oCvkyMSyeOTgJbw_HTMMA9SNLsC_L7wIFB4VBfOZ4HYiDBX9NXnrJj6vgrI3pDl1bVRoKn-RnXg9_SIDtqqLgJK13HexAPnFRdymt1l1tDk1jbihP_4bUuq2b2jTVDaO-wziV08bc1fR502_KSFHyZRdopMgoZU0zkvtLOEXpeafr32lMKLt_cpy5lPINeqV9hbkBAAA/live", true, "Conquerors of Wraeclast", "H4sIAAAAAAAACo2Q0WrDMAxFf2XcZzMSJwuuP2N9HKVosbIJPCfYzlgJ_veRlUFCO9ibhHSPdO-ClCnPCXbBOGUZAywS93OkV88oCvkyMSyeOTgJbw_HTMMA9SNLsC_L7wIFB4VBfOZ4HYiDBX9NXnrJj6vgrI3pDl1bVRoKn-RnXg9_SIDtqqLgJK13HexAPnFRdymt1l1tDk1jbihP_4bUuq2b2jTVDaO-wziV08bc1fR502_KSFHyZRdopMgoZU0zkvtLOEXpeafr32lMKLt_cpy5lPINeqV9hbkBAAA")]
    public void Valid_Link(string text, bool poe2, string league, string id)
    {
        TradeLink.TryParse(text, out var link).Should().BeTrue();
        link.Should().Be(new TradeLink(poe2, league, id));
    }

    [Theory]
    [InlineData("https://www.pathofexile.com/trade/search/Standard/abc/live", false, "Standard", "abc")]
    [InlineData("https://es.pathofexile.com/trade/search/Hardcore%20Trade/xyz_12", false, "Hardcore Trade", "xyz_12")]
    [InlineData("https://pathofexile2.com/trade/search/poe2/Standard/abc_12/live", true, "Standard", "abc_12")]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("hola")]
    [InlineData("http://www.pathofexile.com/trade2/search/poe2/Standard/abc")]
    [InlineData("https://pathofexile.com.evil.example/trade2/search/poe2/Standard/abc")]
    [InlineData("https://evilpathofexile.com/trade2/search/poe2/Standard/abc")]
    [InlineData("https://www.pathofexile.com/trade2/search/poe2/Standard")]
    [InlineData("https://www.pathofexile.com/trade2/search/poe2/a%2Fb/abc")]
    [InlineData("https://www.pathofexile.com/trade2/search/poe2/Standard/ab-c!")]
    public void Invalid_Link(string text)
    {
        TradeLink.TryParse(text, out _).Should().BeFalse();
    }

    [Fact]
    public void Seller_Query_Filters_By_Account_And_Escapes_It()
    {
        using var doc = System.Text.Json.JsonDocument.Parse(SellerService.CreateQuery("Some\"One#1234"));
        doc.RootElement.GetProperty("query").GetProperty("filters").GetProperty("trade_filters")
            .GetProperty("filters").GetProperty("account").GetProperty("input").GetString().Should().Be("Some\"One#1234");
    }
}
