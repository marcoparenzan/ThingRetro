using System.Text.Json;

namespace ThingVCS7800.WebStudio;

/// <summary>Offline validation of the type/required/enum/range keywords used by the shipped schema.
/// Mapper relationships, paths, alignment and placement are checked by the linker.</summary>
public static class ManifestSchema
{
    public static string Json { get; } = Read();
    static string Read()
    {
        using var stream = typeof(ManifestSchema).Assembly.GetManifestResourceStream("thingvcs7800.schema.json")!;
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }
    public static void Validate(string manifest)
    {
        using var schema = JsonDocument.Parse(Json);
        using var value = JsonDocument.Parse(manifest);
        Check(value.RootElement, schema.RootElement, "$", 0);
        CartridgeOptions.ValidateManifest(value.RootElement);
        EditorSettings.FromManifest(value.RootElement);
    }
    static void Check(JsonElement value, JsonElement schema, string path, int depth)
    {
        if (depth > 32) throw new InvalidDataException("Manifest nesting exceeds 32");
        void Fail(string reason) => throw new InvalidDataException($"Manifest {path}: {reason}");
        if (schema.TryGetProperty("type", out var type))
        {
            bool valid = type.GetString() switch
            {
                "object" => value.ValueKind == JsonValueKind.Object,
                "array" => value.ValueKind == JsonValueKind.Array,
                "string" => value.ValueKind == JsonValueKind.String,
                "integer" => value.ValueKind == JsonValueKind.Number && value.TryGetInt32(out _),
                _ => throw new InvalidOperationException("Unsupported shipped schema type")
            };
            if (!valid) Fail("expected " + type.GetString());
        }
        if (schema.TryGetProperty("enum", out var choices) && !choices.EnumerateArray().Any(c => c.ValueKind == value.ValueKind && c.ToString() == value.ToString())) Fail("unsupported value");
        if (value.ValueKind == JsonValueKind.Object)
        {
            if (schema.TryGetProperty("required", out var required)) foreach (var name in required.EnumerateArray())
                if (!value.TryGetProperty(name.GetString()!, out _)) Fail("missing " + name.GetString());
            if (schema.TryGetProperty("properties", out var properties)) foreach (var property in value.EnumerateObject())
                if (properties.TryGetProperty(property.Name, out var rule)) Check(property.Value, rule, path + "." + property.Name, depth + 1);
        }
        if (value.ValueKind == JsonValueKind.Array)
        {
            int length = value.GetArrayLength();
            if (schema.TryGetProperty("minItems", out var min) && length < min.GetInt32()) Fail("too few items");
            if (schema.TryGetProperty("maxItems", out var max) && length > max.GetInt32()) Fail("too many items");
            if (schema.TryGetProperty("items", out var item)) { int index = 0; foreach (var child in value.EnumerateArray()) Check(child, item, $"{path}[{index++}]", depth + 1); }
        }
        if (value.ValueKind == JsonValueKind.String && schema.TryGetProperty("minLength", out var minimumLength) && value.GetString()!.Length < minimumLength.GetInt32()) Fail("empty string");
        if (value.ValueKind == JsonValueKind.Number)
        {
            double number = value.GetDouble();
            if (schema.TryGetProperty("minimum", out var min) && number < min.GetDouble()) Fail("below minimum");
            if (schema.TryGetProperty("maximum", out var max) && number > max.GetDouble()) Fail("above maximum");
        }
    }
}
