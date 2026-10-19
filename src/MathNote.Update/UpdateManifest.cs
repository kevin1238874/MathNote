using System.Text.Json.Serialization;

namespace MathNote.Update;

public enum UpdateChannel
{
    Stable,
    Prerelease
}

public sealed record UpdateManifest
{
    [JsonPropertyName("version")] public required string Version { get; init; }
    [JsonPropertyName("releaseDate")] public required DateTimeOffset ReleaseDate { get; init; }
    [JsonPropertyName("minSupportedVersion")] public required string MinSupportedVersion { get; init; }
    [JsonPropertyName("channel")] public required string Channel { get; init; }
    [JsonPropertyName("installerUrl")] public required string InstallerUrl { get; init; }
    [JsonPropertyName("sha256")] public required string Sha256 { get; init; }
    [JsonPropertyName("installerSizeBytes")] public long InstallerSizeBytes { get; init; }
    [JsonPropertyName("keyId")] public required string KeyId { get; init; }
    [JsonPropertyName("releaseNotesVi")] public string ReleaseNotesVi { get; init; } = string.Empty;
    [JsonPropertyName("releaseNotesEn")] public string ReleaseNotesEn { get; init; } = string.Empty;

    public SemanticVersion ParsedVersion => SemanticVersion.Parse(Version);
    public SemanticVersion ParsedMinimumVersion => SemanticVersion.Parse(MinSupportedVersion);

    public void Validate()
    {
        if (string.IsNullOrWhiteSpace(Version) || string.IsNullOrWhiteSpace(MinSupportedVersion) ||
            string.IsNullOrWhiteSpace(Channel) || string.IsNullOrWhiteSpace(InstallerUrl) ||
            string.IsNullOrWhiteSpace(Sha256) || string.IsNullOrWhiteSpace(KeyId))
            throw new InvalidDataException("The update manifest is missing a required value.");
        SemanticVersion version = ParsedVersion;
        SemanticVersion minimumVersion = ParsedMinimumVersion;
        if (minimumVersion.CompareTo(version) > 0)
            throw new InvalidDataException("The minimum supported version cannot be newer than the offered update.");
        if (!Enum.TryParse<UpdateChannel>(Channel, true, out UpdateChannel channel))
            throw new InvalidDataException("The update manifest contains an unknown release channel.");
        if (channel == UpdateChannel.Stable && version.IsPrerelease)
            throw new InvalidDataException("A prerelease version cannot be published on the stable channel.");
        if (!Uri.TryCreate(InstallerUrl, UriKind.Absolute, out Uri? uri) || uri.Scheme != Uri.UriSchemeHttps)
            throw new InvalidDataException("The update installer must use an absolute HTTPS URL.");
        if (InstallerSizeBytes is <= 0 or > SafeUpdateService.MaximumDownloadBytes)
            throw new InvalidDataException("The update installer size is outside the allowed range.");
        if (Sha256.Length != 64 || !Sha256.All(Uri.IsHexDigit))
            throw new InvalidDataException("The update manifest SHA-256 value is invalid.");
        if (string.IsNullOrWhiteSpace(KeyId) || KeyId.Length > 80)
            throw new InvalidDataException("The update signing key identifier is invalid.");
        if ((ReleaseNotesVi?.Length ?? 0) > 20_000 || (ReleaseNotesEn?.Length ?? 0) > 20_000)
            throw new InvalidDataException("The update release notes are too large.");
    }
}

public enum UpdateAvailability
{
    UpToDate,
    Available,
    ManualUpgradeRequired,
    ChannelMismatch
}

public sealed record UpdateCheckResult(UpdateAvailability Availability, UpdateManifest Manifest);
