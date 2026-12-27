using System.IO;
using System.Text.Json;

namespace poligon_pezeglądarka_grafiki.Model;

/// <summary>Pełny tekst do schowka i ograniczony podgląd dla dużych grafów.</summary>
internal sealed record AiItem(string Title, string Text)
{
    public string Preview => Text.Length <= 16384 ? Text : Text[..16384] + "\n… Skrócono podgląd. Kopiuj pobiera całość.";
}

/// <summary>Statyczna interpretacja parametrów generatora bez uruchamiania węzłów.</summary>
internal sealed record PngAiData(string Status, List<AiItem> Items)
{
    internal static PngAiData Read(Stream stream)
    {
        Dictionary<string, string> fields;
        try { fields = PngText.Read(stream); }
        catch (Exception ex) when (ex is IOException or InvalidDataException or ArgumentException)
        {
            return new("Błąd odczytu tekstu PNG · " + ex.Message, []);
        }
        List<AiItem> items = [];
        List<string> sources = [];
        if (fields.TryGetValue("parameters", out string? parameters))
        {
            sources.Add("AUTOMATIC1111");
            Automatic(parameters, items);
            items.Add(new("parameters · tekst", parameters));
        }
        bool invalid = false;
        foreach (string key in new[] { "prompt", "workflow" })
        {
            if (!fields.TryGetValue(key, out string? json)) continue;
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
        return new(invalid ? "Błąd odczytu JSON · dostępny tekst źródłowy" :
            items.Count == 0 ? "Brak danych AI" : string.Join(" / ", sources), items);
    }

    private static void Automatic(string text, List<AiItem> items)
    {
        string lines = "\n" + text;
        int steps = lines.LastIndexOf("\nSteps:", StringComparison.OrdinalIgnoreCase);
        string prompts = steps < 0 ? lines : lines[..steps];
        int negative = prompts.IndexOf("\nNegative prompt:", StringComparison.OrdinalIgnoreCase);
        Add(items, "Prompt", (negative < 0 ? prompts : prompts[..negative]).Trim());
        if (negative >= 0) Add(items, "Prompt negatywny", prompts[(negative + "\nNegative prompt:".Length)..].Trim());
        if (steps < 0) return;
        foreach (var part in lines[(steps + 1)..].Split(','))
        {
            var pair = part.Split(':', 2);
            if (pair.Length != 2) continue;
            string? label = pair[0].Trim().ToLowerInvariant() switch
            {
                "steps" => "Kroki", "cfg scale" => "CFG", "model" => "Model",
                "sampler" => "Sampler", "seed" => "Seed", _ => null
            };
            if (label != null && !items.Any(i => i.Title == label)) Add(items, label, pair[1].Trim());
        }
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
            Add(items, "Prompt", Scalar(Linked("positive"), "text"));
            Add(items, "Prompt negatywny", Scalar(Linked("negative"), "text"));
            Add(items, "Model", Scalar(Linked("model"), "ckpt_name"));
            Add(items, "Seed", Scalar(inputs, "seed") ?? Scalar(inputs, "noise_seed"));
            Add(items, "Kroki", Scalar(inputs, "steps"));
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
