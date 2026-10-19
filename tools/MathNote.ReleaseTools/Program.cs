using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using MathNote.Update;
using NSec.Cryptography;

var options = args.Chunk(2).Where(pair => pair.Length == 2)
    .ToDictionary(pair => pair[0], pair => pair[1], StringComparer.OrdinalIgnoreCase);
string Required(string name) => options.TryGetValue(name, out string? value) && !string.IsNullOrWhiteSpace(value)
    ? value : throw new ArgumentException($"Missing required option {name}.");

string version = Required("--version");
string minimumVersion = Required("--minimum-version");
string channel = Required("--channel");
string installer = Path.GetFullPath(Required("--installer"));
string installerUrl = Required("--installer-url");
string keyId = Required("--key-id");
string outputDirectory = Path.GetFullPath(Required("--output"));
string privateKeyText = Environment.GetEnvironmentVariable("MATHNOTE_UPDATE_PRIVATE_KEY") ??
    throw new InvalidOperationException("MATHNOTE_UPDATE_PRIVATE_KEY is not configured.");
byte[] privateKeyBytes = Convert.FromBase64String(privateKeyText);
if (!File.Exists(installer)) throw new FileNotFoundException("Installer not found.", installer);

await using var installerStream = File.OpenRead(installer);
string installerHash = Convert.ToHexString(await SHA256.HashDataAsync(installerStream)).ToLowerInvariant();
var manifest = new UpdateManifest
{
    Version = version,
    ReleaseDate = DateTimeOffset.UtcNow,
    MinSupportedVersion = minimumVersion,
    Channel = channel,
    InstallerUrl = installerUrl,
    Sha256 = installerHash,
    InstallerSizeBytes = new FileInfo(installer).Length,
    KeyId = keyId,
    ReleaseNotesVi = Environment.GetEnvironmentVariable("MATHNOTE_RELEASE_NOTES_VI") ??
        "Xem ghi chú phát hành đầy đủ trên trang GitHub chính thức của MathNote.",
    ReleaseNotesEn = Environment.GetEnvironmentVariable("MATHNOTE_RELEASE_NOTES_EN") ??
        "See the complete release notes on the official MathNote GitHub release page."
};
manifest.Validate();
Directory.CreateDirectory(outputDirectory);
byte[] json = JsonSerializer.SerializeToUtf8Bytes(manifest,
    new JsonSerializerOptions(JsonSerializerDefaults.Web) { WriteIndented = true });
byte[] canonical = JsonCanonicalizer.Canonicalize(json);
using Key privateKey = Key.Import(SignatureAlgorithm.Ed25519, privateKeyBytes,
    KeyBlobFormat.RawPrivateKey,
    new KeyCreationParameters { ExportPolicy = KeyExportPolicies.None });
byte[] signature = SignatureAlgorithm.Ed25519.Sign(privateKey, canonical);
await File.WriteAllBytesAsync(Path.Combine(outputDirectory, "version.json"), json);
await File.WriteAllTextAsync(Path.Combine(outputDirectory, "version.json.sig"),
    Convert.ToBase64String(signature), new UTF8Encoding(false));
Console.WriteLine($"Signed update manifest created for MathNote {version}.");
