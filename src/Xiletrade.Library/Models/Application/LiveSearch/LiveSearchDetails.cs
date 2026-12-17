using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.Json;

namespace Xiletrade.Library.Models.Application.LiveSearch;

/// <summary>Readable parts of a live search, kept independent from any UI framework.</summary>
internal static class LiveSearchDetails
{
    internal const string Unavailable = "Sin detalle";

    internal static string Format(byte[] query, Func<string, string> statText, Func<string, string> categoryText)
    {
        if (query is not { Length: > 0 })
        {
            return Unavailable;
        }

        try
        {
            using var document = JsonDocument.Parse(query);
            var root = document.RootElement;
            if (root.ValueKind is not JsonValueKind.Object)
            {
                return Unavailable;
            }
            if (TryGet(root, "query", out var wrapped) && wrapped.ValueKind is JsonValueKind.Object)
            {
                root = wrapped;
            }

            var term = ReadString(root, "term") ?? ReadString(root, "name");
            if (term is null && TryGet(root, "type", out var type))
            {
                term = type.ValueKind is JsonValueKind.String ? type.GetString()
                    : type.ValueKind is JsonValueKind.Object ? ReadString(type, "option") : null;
                term = string.IsNullOrWhiteSpace(term) ? null : term;
            }

            var categoryId = ReadStringPath(root, "filters", "type_filters", "filters", "category", "option");
            var price = ReadPath(root, "filters", "trade_filters", "filters", "price");
            var stats = ReadStats(root, statText);
            if (term is null && categoryId is null && price.ValueKind is not JsonValueKind.Object && stats.Count is 0)
            {
                return Unavailable;
            }

            var lines = new List<string>(3 + stats.Count)
            {
                term ?? "Búsqueda",
                "Categoría: " + (categoryId is null ? "Todas" : categoryText?.Invoke(categoryId) ?? categoryId),
                "Precio: " + FormatRange(price)
            };
            lines.AddRange(stats);
            return string.Join(Environment.NewLine, lines);
        }
        catch (JsonException)
        {
            return Unavailable;
        }
        catch (ArgumentException)
        {
            return Unavailable;
        }
    }

    private static List<string> ReadStats(JsonElement root, Func<string, string> statText)
    {
        var lines = new List<string>();
        if (!TryGet(root, "stats", out var groups) || groups.ValueKind is not JsonValueKind.Array)
        {
            return lines;
        }

        foreach (var group in groups.EnumerateArray())
        {
            if (!TryGet(group, "filters", out var filters) || filters.ValueKind is not JsonValueKind.Array)
            {
                continue;
            }
            var excluded = ReadString(group, "type") is "not";
            foreach (var filter in filters.EnumerateArray())
            {
                if (TryGet(filter, "disabled", out var disabled) && disabled.ValueKind is JsonValueKind.True)
                {
                    continue;
                }
                var id = ReadString(filter, "id");
                var value = ReadPath(filter, "value");
                var range = FormatRange(value);
                if (id is null)
                {
                    continue;
                }
                var text = statText?.Invoke(id);
                lines.Add("• " + (excluded ? "Sin: " : "") + (string.IsNullOrWhiteSpace(text) ? id : text)
                    + (range is "sin límite" ? "" : ": " + range));
            }
        }
        return lines;
    }

    private static string FormatRange(JsonElement range)
    {
        if (range.ValueKind is not JsonValueKind.Object)
        {
            return "sin límite";
        }
        var min = ReadNumber(range, "min");
        var max = ReadNumber(range, "max");
        if (min is null && max is null)
        {
            return "sin límite";
        }
        if (min is not null && max is not null)
        {
            return min == max ? min : min + " - " + max;
        }
        return min is not null ? "min " + min : "max " + max;
    }

    private static string ReadNumber(JsonElement element, string name)
    {
        if (!TryGet(element, name, out var value))
        {
            return null;
        }
        if (value.ValueKind is JsonValueKind.Number && value.TryGetDouble(out var number))
        {
            return number.ToString("0.##", CultureInfo.InvariantCulture);
        }
        return value.ValueKind is JsonValueKind.String ? value.GetString() : null;
    }

    private static string ReadStringPath(JsonElement element, params string[] path)
    {
        var value = ReadPath(element, path);
        return value.ValueKind is JsonValueKind.String ? value.GetString() : null;
    }

    private static JsonElement ReadPath(JsonElement element, params string[] path)
    {
        foreach (var name in path)
        {
            if (!TryGet(element, name, out element))
            {
                return default;
            }
        }
        return element;
    }

    private static string ReadString(JsonElement element, string name)
    {
        if (!TryGet(element, name, out var value) || value.ValueKind is not JsonValueKind.String)
        {
            return null;
        }
        var text = value.GetString();
        return string.IsNullOrWhiteSpace(text) ? null : text;
    }

    private static bool TryGet(JsonElement element, string name, out JsonElement value)
    {
        if (element.ValueKind is JsonValueKind.Object)
        {
            return element.TryGetProperty(name, out value);
        }
        value = default;
        return false;
    }
}
