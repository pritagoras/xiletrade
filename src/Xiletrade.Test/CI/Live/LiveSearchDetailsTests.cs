using System.IO.Compression;
using System.Text;
using FluentAssertions;
using Xiletrade.Library.Models.Application.LiveSearch;
using Xiletrade.Library.Shared;

namespace Xiletrade.Test.CI.Live;

public sealed class LiveSearchDetailsTests
{
    private const string Query = "{\"status\":{\"option\":\"available\"},\"term\":\"Nascent Hope\",\"stats\":[{\"type\":\"and\",\"filters\":[{\"id\":\"explicit.stat_828533480\",\"value\":{\"min\":25},\"disabled\":false}]}],\"filters\":{\"type_filters\":{\"filters\":{\"category\":{\"option\":\"accessory.amulet\"}}},\"trade_filters\":{\"filters\":{\"price\":{\"min\":1,\"max\":12}}}}}";

    [Fact]
    public void Query_Json_Shows_Name_Category_Price_And_Translated_Stats()
    {
        var details = LiveSearchDetails.Format(Encoding.UTF8.GetBytes(Query), StatText, CategoryText);

        details.Should().Be("Nascent Hope" + Environment.NewLine
            + "Categoría: Amuletos" + Environment.NewLine
            + "Precio: 1 - 12" + Environment.NewLine
            + "• +25 a la vida máxima: min 25");
    }

    [Fact]
    public void Gzip_Base64Url_Link_Id_Shows_Wrapped_Query_Details()
    {
        var id = EncodeGzipBase64Url(Encoding.UTF8.GetBytes("{\"query\":" + Query + "}"));

        TradeLink.TryDecodeQuery(id, out var query).Should().BeTrue();
        LiveSearchDetails.Format(query, StatText, CategoryText).Should().Contain("Nascent Hope").And.Contain("Precio: 1 - 12");
    }

    [Fact]
    public void Invalid_Link_Id_Falls_Back_To_Sin_Detalle()
    {
        var details = TradeLink.TryDecodeQuery("shortPoe1Id", out var query)
            ? LiveSearchDetails.Format(query, StatText, CategoryText)
            : LiveSearchDetails.Unavailable;

        query.Should().BeNull();
        details.Should().Be("Sin detalle");
    }

    [Fact]
    public void Stats_Without_Range_Are_Shown()
    {
        var query = "{\"stats\":[{\"type\":\"and\",\"filters\":[{\"id\":\"explicit.stat_828533480\"}]},"
            + "{\"type\":\"not\",\"filters\":[{\"id\":\"explicit.stat_1\",\"value\":{}}]}]}";

        var lines = LiveSearchDetails.Format(Encoding.UTF8.GetBytes(query), StatText, CategoryText).Split(Environment.NewLine);

        lines.Should().Contain("• +25 a la vida máxima").And.Contain("• Sin: explicit.stat_1");
    }

    private static string StatText(string id) => id == "explicit.stat_828533480" ? "+25 a la vida máxima" : null;

    private static string CategoryText(string id) => id == "accessory.amulet" ? "Amuletos" : null;

    private static string EncodeGzipBase64Url(byte[] content)
    {
        using var compressed = new MemoryStream();
        using (var gzip = new GZipStream(compressed, CompressionMode.Compress, leaveOpen: true))
        {
            gzip.Write(content);
        }
        return Convert.ToBase64String(compressed.ToArray()).TrimEnd('=').Replace('+', '-').Replace('/', '_');
    }
}
