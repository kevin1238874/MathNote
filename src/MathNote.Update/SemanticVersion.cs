using System.Text.RegularExpressions;

namespace MathNote.Update;

public sealed partial class SemanticVersion : IComparable<SemanticVersion>
{
    private SemanticVersion(int major, int minor, int patch, string[] prerelease, string? build)
    {
        Major = major;
        Minor = minor;
        Patch = patch;
        Prerelease = prerelease;
        BuildMetadata = build;
    }

    public int Major { get; }
    public int Minor { get; }
    public int Patch { get; }
    public IReadOnlyList<string> Prerelease { get; }
    public string? BuildMetadata { get; }
    public bool IsPrerelease => Prerelease.Count > 0;

    public static SemanticVersion Parse(string value)
    {
        if (value is null) throw new ArgumentNullException(nameof(value));
        Match match = SemVerPattern().Match(value.Trim());
        if (!match.Success) throw new FormatException($"'{value}' is not a valid semantic version.");
        return new SemanticVersion(
            int.Parse(match.Groups["major"].Value, System.Globalization.CultureInfo.InvariantCulture),
            int.Parse(match.Groups["minor"].Value, System.Globalization.CultureInfo.InvariantCulture),
            int.Parse(match.Groups["patch"].Value, System.Globalization.CultureInfo.InvariantCulture),
            match.Groups["pre"].Success ? match.Groups["pre"].Value.Split('.') : [],
            match.Groups["build"].Success ? match.Groups["build"].Value : null);
    }

    public static bool TryParse(string? value, out SemanticVersion? version)
    {
        version = null;
        if (string.IsNullOrWhiteSpace(value)) return false;
        try
        {
            version = Parse(value);
            return true;
        }
        catch (FormatException)
        {
            return false;
        }
    }

    public int CompareTo(SemanticVersion? other)
    {
        if (other is null) return 1;
        int core = Major.CompareTo(other.Major);
        if (core == 0) core = Minor.CompareTo(other.Minor);
        if (core == 0) core = Patch.CompareTo(other.Patch);
        if (core != 0) return core;
        if (!IsPrerelease && !other.IsPrerelease) return 0;
        if (!IsPrerelease) return 1;
        if (!other.IsPrerelease) return -1;
        int count = System.Math.Max(Prerelease.Count, other.Prerelease.Count);
        for (int index = 0; index < count; index++)
        {
            if (index == Prerelease.Count) return -1;
            if (index == other.Prerelease.Count) return 1;
            string left = Prerelease[index];
            string right = other.Prerelease[index];
            bool leftNumber = int.TryParse(left, out int leftValue);
            bool rightNumber = int.TryParse(right, out int rightValue);
            int result = leftNumber && rightNumber
                ? leftValue.CompareTo(rightValue)
                : leftNumber ? -1 : rightNumber ? 1 : string.CompareOrdinal(left, right);
            if (result != 0) return result;
        }
        return 0;
    }

    public override string ToString() =>
        $"{Major}.{Minor}.{Patch}" +
        (IsPrerelease ? $"-{string.Join('.', Prerelease)}" : string.Empty) +
        (BuildMetadata is null ? string.Empty : $"+{BuildMetadata}");

    [GeneratedRegex("^(?<major>0|[1-9]\\d*)\\.(?<minor>0|[1-9]\\d*)\\.(?<patch>0|[1-9]\\d*)(?:-(?<pre>(?:0|[1-9]\\d*|[0-9A-Za-z-]*[A-Za-z-][0-9A-Za-z-]*)(?:\\.(?:0|[1-9]\\d*|[0-9A-Za-z-]*[A-Za-z-][0-9A-Za-z-]*))*))?(?:\\+(?<build>[0-9A-Za-z-]+(?:\\.[0-9A-Za-z-]+)*))?$")]
    private static partial Regex SemVerPattern();
}
