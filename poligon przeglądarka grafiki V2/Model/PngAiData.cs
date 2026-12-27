using System.IO;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace poligon_pezeglądarka_grafiki.Model;

/// <summary>Pełny tekst do schowka i ograniczony podgląd dla dużych grafów.</summary>
internal sealed record AiItem(string Title, string Text)
{
    public string Preview => Text.Length <= 16384 ? Text : Text[..16384] + Txt.Get("Message.NPreviewShortenedCopyRetrievesThe");
}

/// <summary>Statyczna interpretacja parametrów generatora bez uruchamiania węzłów.</summary>
internal sealed record PngAiData(string Status, List<AiItem> Items)
{
    public AiItem? Negative => Items.FirstOrDefault(item => item.Title == Txt.Get("UI.NegativePrompt"));

    internal static PngAiData Read(Stream stream)
    {
        Dictionary<string, string> fields;
        try { fields = PngText.Read(stream); }
        catch (Exception ex) when (ex is IOException or InvalidDataException or ArgumentException)
        {
            return new(Txt.Get("Message.ErrorReadingPngText") + ex.Message, []);
        }
        List<AiItem> items = [];
        List<string> sources = [];
        if (fields.TryGetValue("parameters", out string? parameters))
        {
            sources.Add("AUTOMATIC1111");
            Automatic(parameters, items);
            items.Add(new(Txt.Get("Message.ParametersText"), parameters));
        }
        bool invalid = false;
        foreach (string key in new[] { "prompt", "workflow" })
        {
            if (!fields.TryGetValue(key, out string? json)) continue;
            if (key == "prompt" && fields.ContainsKey("negative") && !json.TrimStart().StartsWith('{'))
            {
                Add(items, "Prompt", json);
                continue;
            }
            if (!sources.Contains("ComfyUI")) sources.Add("ComfyUI");
            try
            {
                using var doc = JsonDocument.Parse(json);
                if (doc.RootElement.ValueKind != JsonValueKind.Object) invalid = true;
                else if (key == "prompt") Comfy(doc.RootElement, items);
            }
            catch (Exception ex) when (ex is JsonException or InvalidOperationException) { invalid = true; }
            items.Add(new(key + " · JSON", json));
        }
        if (fields.TryGetValue("negative", out string? negative))
        {
            if (sources.Count == 0) sources.Add("PNG");
            if (!items.Any(i => i.Title == Txt.Get("UI.NegativePrompt"))) Add(items, Txt.Get("UI.NegativePrompt"), negative);
        }
        return new(invalid ? Txt.Get("Message.JsonReadErrorSourceTextAvailable") :
            items.Count == 0 ? Txt.Get("Message.NoAiData") : string.Join(" / ", sources), items);
    }

    private static void Automatic(string text, List<AiItem> items)
    {
        string lines = "\n" + text.ReplaceLineEndings("\n");
        var options = RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.NonBacktracking;
        var step = Regex.Match(lines, @"\n[ \t]*Steps[ \t]*:", options);
        int steps = step.Success ? step.Index : -1;
        string prompts = steps < 0 ? lines : lines[..steps];
        var negative = Regex.Match(prompts, @"(?:\n[ \t]*|[ \t]+)Negative[ \t_]+prompt[ \t]*:", options);
        Add(items, "Prompt", (negative.Success ? prompts[..negative.Index] : prompts).Trim());
        if (negative.Success) Add(items, Txt.Get("UI.NegativePrompt"), prompts[(negative.Index + negative.Length)..].Trim());
        if (steps < 0) return;
        foreach (var part in lines[(steps + 1)..].Split(','))
        {
            var pair = part.Split(':', 2);
            if (pair.Length != 2) continue;
            string? label = pair[0].Trim().ToLowerInvariant() switch
            {
                "steps" => Txt.Get("Message.Steps"), "cfg scale" => "CFG", "model" => "Model",
                "sampler" => "Sampler", "seed" => "Seed", _ => null
            };
            if (label != null && !items.Any(i => i.Title == label)) Add(items, label, pair[1].Trim());
        }
    }

    /// <summary>Śledzi połączenia tekstu i kondycjonowania z ograniczeniem cykli i głębokości.</summary>
    private static string? Prompt(JsonElement graph, JsonElement inputs, string role)
    {
        HashSet<string> visited = [];
        string? Follow(JsonElement value)
        {
            if (value.ValueKind == JsonValueKind.String) return value.GetString();
            if (value.ValueKind != JsonValueKind.Array || value.GetArrayLength() == 0 || visited.Count >= 32) return null;
            string id = value[0].ToString();
            if (!visited.Add(id)) return null;
            var node = Field(graph, id);
            var args = Field(node, "inputs");
            if (Field(node, "class_type").ToString() == "ControlNetApplyAdvanced" && value.GetArrayLength() > 1)
                return Follow(Field(args, value[1].ToString() == "1" ? "negative" : "positive"));
            foreach (string key in new[] { role, "conditioning", "conditioning_1", "conditioning_2", "text", "text_g", "text_l", "string", "value" })
                if (Follow(Field(args, key)) is string result && !string.IsNullOrWhiteSpace(result)) return result;
            return null;
        }
        return Follow(Field(inputs, role));
    }

    /// <summary>Powiązania samplera określają role promptów niezależnie od kolejności węzłów.</summary>
    private static void Comfy(JsonElement graph, List<AiItem> items)
    {
        foreach (var node in graph.EnumerateObject())
        {
            if (Field(node.Value, "class_type").ToString() is not ("KSampler" or "KSamplerAdvanced")) continue;
            var inputs = Field(node.Value, "inputs");
            JsonElement Linked(string name)
            {
                var link = Field(inputs, name);
                if (link.ValueKind != JsonValueKind.Array || link.GetArrayLength() == 0) return default;
                return Field(Field(graph, link[0].ToString()), "inputs");
            }
            Add(items, "Prompt", Prompt(graph, inputs, "positive"));
            Add(items, Txt.Get("UI.NegativePrompt"), Prompt(graph, inputs, "negative"));
            Add(items, "Model", Scalar(Linked("model"), "ckpt_name"));
            Add(items, "Seed", Scalar(inputs, "seed") ?? Scalar(inputs, "noise_seed"));
            Add(items, Txt.Get("Message.Steps"), Scalar(inputs, "steps"));
            Add(items, "Sampler", Scalar(inputs, "sampler_name"));
            Add(items, "CFG", Scalar(inputs, "cfg"));
            break;
        }
    }

    private static JsonElement Field(JsonElement obj, string name) =>
        obj.ValueKind == JsonValueKind.Object && obj.TryGetProperty(name, out var value) ? value : default;

    private static string? Scalar(JsonElement obj, string name)
    {
        var value = Field(obj, name);
        return value.ValueKind is JsonValueKind.String or JsonValueKind.Number ? value.ToString() : null;
    }

    private static void Add(List<AiItem> items, string title, string? value)
    {
        if (!string.IsNullOrWhiteSpace(value)) items.Add(new(title, value));
    }
}
