using System.Text.Json.Serialization;

namespace Xiletrade.Library.Models.Application.Configuration.DTO;

/// <summary>A saved live search, either its original query or the trade link it came from.</summary>
public sealed class LiveSearchPreset
{
    [JsonPropertyName("name")]
    public string Name { get; set; }

    [JsonPropertyName("poe2")]
    public bool Poe2 { get; set; }

    [JsonIgnore]
    public string GameLabel => Poe2 ? "PoE 2" : "PoE 1";

    /// <summary>Text of the preset in the list of the saved live searches.</summary>
    [JsonIgnore]
    public string DisplayName => Name + "  ·  " + GameLabel + "  ·  " + League;

    [JsonPropertyName("league")]
    public string League { get; set; }

    /// <summary>Original search JSON for form and Hunt live searches.</summary>
    [JsonPropertyName("query")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public byte[] Query { get; set; }

    /// <summary>Original URL for link live searches, including ids that cannot be decoded locally.</summary>
    [JsonPropertyName("link")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string Link { get; set; }
}
