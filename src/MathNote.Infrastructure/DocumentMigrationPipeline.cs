using System.Text.Json;
using System.Text.Json.Nodes;
using MathNote.Domain;

namespace MathNote.Infrastructure;

/// <summary>
/// Sequential, non-destructive manifest migration. Steps operate on a JSON tree so unknown
/// members are retained rather than being erased by an old CLR model.
/// </summary>
public sealed class DocumentMigrationPipeline
{
    private readonly IReadOnlyDictionary<int, Func<JsonObject, JsonObject>> _steps;

    public DocumentMigrationPipeline()
    {
        _steps = new Dictionary<int, Func<JsonObject, JsonObject>>
        {
            [0] = UpgradeZeroToOne
        };
    }

    public JsonObject UpgradeToLatest(JsonObject source)
    {
        ArgumentNullException.ThrowIfNull(source);
        var result = (JsonObject)source.DeepClone();
        int version = ReadVersion(result);
        if (version < 0)
            throw new InvalidDataException("The notebook has an invalid document schema version.");
        if (version > DocumentSchema.CurrentVersion)
            throw new NotSupportedException(
                $"This notebook uses schema v{version}, but this MathNote build supports up to v{DocumentSchema.CurrentVersion}. " +
                "Open it with a newer MathNote version. The original file was not changed.");

        while (version < DocumentSchema.CurrentVersion)
        {
            if (!_steps.TryGetValue(version, out var step))
                throw new NotSupportedException($"No migration is registered from schema v{version}.");
            result = step(result);
            int next = ReadVersion(result);
            if (next != version + 1)
                throw new InvalidDataException($"Migration v{version} produced invalid schema v{next}.");
            version = next;
        }
        return result;
    }

    public static int ReadVersion(JsonObject source)
    {
        JsonNode? value = source["documentSchemaVersion"] ?? source["DocumentSchemaVersion"];
        if (value is null) return 0;
        try { return value.GetValue<int>(); }
        catch (Exception exception) when (exception is InvalidOperationException or FormatException)
        {
            throw new InvalidDataException("The notebook schema version is not an integer.", exception);
        }
    }

    private static JsonObject UpgradeZeroToOne(JsonObject source)
    {
        // System.Text.Json's web defaults deserialize property names case-insensitively.
        // Keeping both a legacy PascalCase key and the new camelCase key therefore makes
        // the migrated manifest ambiguous and can throw a duplicate-key JsonException.
        // Normalize in-place before adding any defaults so v0 manifests keep their data.
        NormalizePropertyName(source, "documentSchemaVersion", JsonValue.Create(0)!);
        source["documentSchemaVersion"] = 1;
        NormalizePropertyName(source, "revision", JsonValue.Create(0L)!);
        foreach (string property in new[]
        {
            "pages", "points", "geometry", "graphs", "threeDWorkspaces",
            "statisticsWorkspaces", "casCells", "groups", "textWidgets", "imageWidgets"
        })
            NormalizePropertyName(source, property, new JsonArray());
        return source;
    }

    private static void NormalizePropertyName(JsonObject source, string canonicalName, JsonNode defaultValue)
    {
        var matches = source
            .Where(pair => string.Equals(pair.Key, canonicalName, StringComparison.OrdinalIgnoreCase))
            .Select(pair => pair.Key)
            .ToList();
        string? canonicalKey = matches.FirstOrDefault(key => key == canonicalName);
        JsonNode? value = canonicalKey is null ? null : source[canonicalKey];

        foreach (string alternateKey in matches.Where(key => key != canonicalName))
        {
            JsonNode? alternate = source[alternateKey];
            if (value is null)
                value = alternate;
            else if (alternate is not null && !JsonNode.DeepEquals(value, alternate))
                throw new InvalidDataException(
                    $"The legacy notebook contains conflicting '{canonicalName}' properties with different casing.");
            source.Remove(alternateKey);
        }

        if (canonicalKey is not null)
            source.Remove(canonicalKey);
        source[canonicalName] = value?.DeepClone() ?? defaultValue;
    }
}
