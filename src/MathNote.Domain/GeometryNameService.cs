namespace MathNote.Domain;

/// <summary>
/// Keeps persisted geometry names LaTeX-friendly while providing predictable
/// collision handling and a compact user-facing subscript representation.
/// </summary>
public static class GeometryNameService
{
    private const string NormalDigits = "0123456789";
    private const string SubscriptDigits = "₀₁₂₃₄₅₆₇₈₉";

    public static string Normalize(string? value)
    {
        string text = (value ?? string.Empty).Trim();
        if (text.Length == 0) return text;

        var normalized = new System.Text.StringBuilder(text.Length + 2);
        bool inSubscriptRun = false;
        foreach (char character in text)
        {
            int subscript = SubscriptDigits.IndexOf(character);
            if (subscript >= 0)
            {
                if (!inSubscriptRun && (normalized.Length == 0 || normalized[^1] != '_'))
                    normalized.Append('_');
                normalized.Append(NormalDigits[subscript]);
                inSubscriptRun = true;
                continue;
            }
            inSubscriptRun = false;
            normalized.Append(character);
        }

        text = normalized.ToString();
        int braceStart = text.LastIndexOf("_{", StringComparison.Ordinal);
        if (braceStart >= 0 && text.EndsWith('}'))
        {
            string digits = text[(braceStart + 2)..^1];
            if (digits.Length > 0 && digits.All(char.IsDigit))
                text = text[..braceStart] + "_" + digits;
        }
        return text;
    }

    public static string ToDisplayName(string? value)
    {
        string text = Normalize(value);
        if (text.Length == 0) return text;
        var display = new System.Text.StringBuilder(text.Length);
        for (int index = 0; index < text.Length; index++)
        {
            if (text[index] == '_' && index + 1 < text.Length && char.IsDigit(text[index + 1]))
            {
                index++;
                while (index < text.Length && char.IsDigit(text[index]))
                {
                    display.Append(SubscriptDigits[text[index] - '0']);
                    index++;
                }
                index--;
                continue;
            }
            display.Append(text[index]);
        }
        return display.ToString();
    }

    public static string FamilyRoot(string? value)
    {
        string name = Normalize(value);
        int separator = name.LastIndexOf('_');
        if (separator <= 0 || separator == name.Length - 1) return name;
        return name[(separator + 1)..].All(char.IsDigit) ? name[..separator] : name;
    }

    public static string NextAvailableIndexedName(string familyName, IEnumerable<string> occupiedNames)
    {
        string root = FamilyRoot(familyName);
        if (string.IsNullOrWhiteSpace(root)) root = "Object";
        var occupied = occupiedNames.Select(Normalize)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        for (int index = 1; index < 100_000; index++)
        {
            string candidate = $"{root}_{index}";
            if (!occupied.Contains(candidate)) return candidate;
        }
        throw new InvalidOperationException("Too many objects share this name family.");
    }
}
