using System.Text.Json;
using NSec.Cryptography;

namespace MathNote.Update;

public sealed class ManifestSignatureVerifier(
    IReadOnlyDictionary<string, byte[]> trustedKeys,
    IReadOnlySet<string>? revokedKeyIds = null)
{
    public bool Verify(ReadOnlySpan<byte> manifestBytes, ReadOnlySpan<byte> signature, string keyId)
    {
        if (string.IsNullOrWhiteSpace(keyId) ||
            revokedKeyIds?.Contains(keyId) == true ||
            !trustedKeys.TryGetValue(keyId, out byte[]? keyBytes) ||
            keyBytes.Length != 32 || signature.Length != 64)
            return false;
        byte[] canonical = JsonCanonicalizer.Canonicalize(manifestBytes);
        PublicKey key = PublicKey.Import(SignatureAlgorithm.Ed25519, keyBytes, KeyBlobFormat.RawPublicKey);
        return SignatureAlgorithm.Ed25519.Verify(key, canonical, signature);
    }
}

public static class JsonCanonicalizer
{
    public static byte[] Canonicalize(ReadOnlySpan<byte> json)
    {
        using JsonDocument document = JsonDocument.Parse(json.ToArray());
        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream, new JsonWriterOptions { Indented = false }))
            WriteElement(writer, document.RootElement);
        return stream.ToArray();
    }

    private static void WriteElement(Utf8JsonWriter writer, JsonElement element)
    {
        switch (element.ValueKind)
        {
            case JsonValueKind.Object:
                writer.WriteStartObject();
                JsonProperty[] properties = element.EnumerateObject().ToArray();
                var propertyNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (JsonProperty property in properties)
                    if (!propertyNames.Add(property.Name))
                        throw new InvalidDataException(
                            $"Duplicate or case-ambiguous JSON property '{property.Name}' is not allowed.");
                foreach (JsonProperty property in properties.OrderBy(value => value.Name, StringComparer.Ordinal))
                {
                    writer.WritePropertyName(property.Name);
                    WriteElement(writer, property.Value);
                }
                writer.WriteEndObject();
                break;
            case JsonValueKind.Array:
                writer.WriteStartArray();
                foreach (JsonElement value in element.EnumerateArray()) WriteElement(writer, value);
                writer.WriteEndArray();
                break;
            case JsonValueKind.String: writer.WriteStringValue(element.GetString()); break;
            case JsonValueKind.Number:
                if (element.TryGetInt64(out long integer)) writer.WriteNumberValue(integer);
                else if (element.TryGetDecimal(out decimal decimalValue)) writer.WriteNumberValue(decimalValue);
                else writer.WriteNumberValue(element.GetDouble());
                break;
            case JsonValueKind.True: writer.WriteBooleanValue(true); break;
            case JsonValueKind.False: writer.WriteBooleanValue(false); break;
            case JsonValueKind.Null: writer.WriteNullValue(); break;
            default: throw new InvalidDataException("Unsupported JSON value in update manifest.");
        }
    }
}
