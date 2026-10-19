using System.Diagnostics;
using System.Net;
using System.Security.Cryptography;
using System.Text.Json;

namespace MathNote.Update;

public sealed class SafeUpdateService
{
    public const long MaximumDownloadBytes = 200L * 1024 * 1024;
    private const int MaximumManifestBytes = 1024 * 1024;
    private readonly HttpClient _httpClient;
    private readonly Uri _manifestUri;
    private readonly ManifestSignatureVerifier _signatureVerifier;
    private readonly IAuthenticodeVerifier _authenticodeVerifier;
    private readonly UpdateStateStore _stateStore;
    private readonly string _downloadDirectory;

    public SafeUpdateService(
        HttpClient httpClient,
        Uri manifestUri,
        IReadOnlyDictionary<string, byte[]> trustedKeys,
        IAuthenticodeVerifier authenticodeVerifier,
        string dataDirectory,
        IReadOnlySet<string>? revokedKeyIds = null)
    {
        ArgumentNullException.ThrowIfNull(httpClient);
        ArgumentNullException.ThrowIfNull(manifestUri);
        if (manifestUri.Scheme != Uri.UriSchemeHttps)
            throw new ArgumentException("The update manifest must use HTTPS.", nameof(manifestUri));
        _httpClient = httpClient;
        _httpClient.Timeout = TimeSpan.FromSeconds(30);
        _manifestUri = manifestUri;
        _signatureVerifier = new ManifestSignatureVerifier(trustedKeys, revokedKeyIds);
        _authenticodeVerifier = authenticodeVerifier;
        _downloadDirectory = Path.Combine(dataDirectory, "Updates");
        _stateStore = new UpdateStateStore(Path.Combine(_downloadDirectory, "update-state.json"));
    }

    public async Task<UpdateCheckResult> CheckAsync(
        SemanticVersion currentVersion,
        UpdateChannel selectedChannel,
        CancellationToken cancellationToken = default)
    {
        byte[] manifestBytes = await DownloadSmallAsync(_manifestUri, cancellationToken);
        Uri signatureUri = new(_manifestUri.AbsoluteUri + ".sig");
        byte[] encodedSignature = await DownloadSmallAsync(signatureUri, cancellationToken);
        byte[] signature;
        try { signature = Convert.FromBase64String(System.Text.Encoding.UTF8.GetString(encodedSignature).Trim()); }
        catch (FormatException exception) { throw new InvalidDataException("The update signature is malformed.", exception); }

        using JsonDocument untrusted = JsonDocument.Parse(manifestBytes);
        if (!untrusted.RootElement.TryGetProperty("keyId", out JsonElement keyElement))
            throw new InvalidDataException("The update manifest has no signing key identifier.");
        string keyId = keyElement.GetString() ?? string.Empty;
        if (!_signatureVerifier.Verify(manifestBytes, signature, keyId))
            throw new CryptographicException("The update manifest signature is not trusted.");

        UpdateManifest manifest = JsonSerializer.Deserialize<UpdateManifest>(manifestBytes,
            new JsonSerializerOptions(JsonSerializerDefaults.Web)) ??
            throw new InvalidDataException("The update manifest is invalid.");
        manifest.Validate();
        UpdateChannel manifestChannel = Enum.Parse<UpdateChannel>(manifest.Channel, true);
        UpdateAvailability availability = manifestChannel != selectedChannel
            ? UpdateAvailability.ChannelMismatch
            : currentVersion.CompareTo(manifest.ParsedMinimumVersion) < 0
                ? UpdateAvailability.ManualUpgradeRequired
                : manifest.ParsedVersion.CompareTo(currentVersion) > 0
                    ? UpdateAvailability.Available
                    : UpdateAvailability.UpToDate;
        await _stateStore.SaveAsync(new UpdateState
        {
            Stage = availability == UpdateAvailability.Available ? UpdateStage.Discovered : UpdateStage.Idle,
            Version = manifest.Version
        }, cancellationToken);
        return new UpdateCheckResult(availability, manifest);
    }

    public async Task<string> DownloadAndVerifyAsync(
        UpdateManifest manifest,
        IProgress<double>? progress = null,
        CancellationToken cancellationToken = default)
    {
        manifest.Validate();
        Directory.CreateDirectory(_downloadDirectory);
        foreach (string abandonedPartial in Directory.EnumerateFiles(_downloadDirectory, "*.partial"))
        {
            try { File.Delete(abandonedPartial); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
        string finalPath = Path.Combine(_downloadDirectory, $"MathNote-Setup-{manifest.Version}.exe");
        string partialPath = finalPath + $".{Guid.NewGuid():N}.partial";
        await _stateStore.SaveAsync(new UpdateState
        {
            Stage = UpdateStage.Downloading, Version = manifest.Version
        }, cancellationToken);
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, manifest.InstallerUrl);
            using HttpResponseMessage response = await _httpClient.SendAsync(request,
                HttpCompletionOption.ResponseHeadersRead, cancellationToken);
            response.EnsureSuccessStatusCode();
            if (response.Content.Headers.ContentLength is > MaximumDownloadBytes ||
                response.Content.Headers.ContentLength != manifest.InstallerSizeBytes)
                throw new InvalidDataException("The server-reported installer size does not match the signed manifest.");

            long total = 0;
            string actualHash;
            await using (Stream input = await response.Content.ReadAsStreamAsync(cancellationToken))
            await using (var output = new FileStream(partialPath, FileMode.CreateNew, FileAccess.Write,
                             FileShare.None, 81920, FileOptions.Asynchronous | FileOptions.WriteThrough))
            {
                using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
                byte[] buffer = new byte[81920];
                int read;
                while ((read = await input.ReadAsync(buffer, cancellationToken)) > 0)
                {
                    total += read;
                    if (total > MaximumDownloadBytes || total > manifest.InstallerSizeBytes)
                        throw new InvalidDataException("The downloaded installer exceeded its signed size.");
                    await output.WriteAsync(buffer.AsMemory(0, read), cancellationToken);
                    hash.AppendData(buffer, 0, read);
                    progress?.Report((double)total / manifest.InstallerSizeBytes);
                }
                await output.FlushAsync(cancellationToken);
                output.Flush(true);
                actualHash = Convert.ToHexString(hash.GetHashAndReset());
            }
            if (total != manifest.InstallerSizeBytes)
                throw new InvalidDataException("The downloaded installer is incomplete.");
            if (!actualHash.Equals(manifest.Sha256, StringComparison.OrdinalIgnoreCase))
                throw new CryptographicException("The downloaded installer SHA-256 does not match the signed manifest.");
            if (!_authenticodeVerifier.IsTrusted(partialPath))
                throw new CryptographicException("Windows could not verify the installer publisher signature.");

            await _stateStore.SaveAsync(new UpdateState
            {
                Stage = UpdateStage.Verified,
                Version = manifest.Version,
                InstallerPath = partialPath
            }, cancellationToken);
            File.Move(partialPath, finalPath, overwrite: true);
            await _stateStore.SaveAsync(new UpdateState
            {
                Stage = UpdateStage.AwaitingConsent,
                Version = manifest.Version,
                InstallerPath = finalPath
            }, cancellationToken);
            return finalPath;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            await _stateStore.SaveAsync(new UpdateState
            {
                Stage = UpdateStage.Discovered, Version = manifest.Version
            }, CancellationToken.None);
            throw;
        }
        catch (Exception exception)
        {
            await _stateStore.SaveAsync(new UpdateState
            {
                Stage = UpdateStage.Failed, Version = manifest.Version, Error = exception.Message
            }, CancellationToken.None);
            throw;
        }
        finally
        {
            if (File.Exists(partialPath)) File.Delete(partialPath);
        }
    }

    public async Task LaunchInstallerWithConsentAsync(string installerPath, CancellationToken cancellationToken = default)
    {
        string fullPath = Path.GetFullPath(installerPath);
        UpdateState readyState = await _stateStore.LoadAsync(cancellationToken);
        if (!fullPath.StartsWith(Path.GetFullPath(_downloadDirectory) + Path.DirectorySeparatorChar,
                StringComparison.OrdinalIgnoreCase) ||
            readyState.Stage != UpdateStage.AwaitingConsent ||
            !string.Equals(Path.GetFullPath(readyState.InstallerPath ?? string.Empty), fullPath,
                StringComparison.OrdinalIgnoreCase) ||
            !File.Exists(fullPath) ||
            !_authenticodeVerifier.IsTrusted(fullPath))
            throw new InvalidOperationException(
                "The installer is not the verified update awaiting consent, or its publisher is no longer trusted.");
        await _stateStore.SaveAsync(new UpdateState
        {
            Stage = UpdateStage.Installing,
            Version = readyState.Version,
            InstallerPath = fullPath
        }, cancellationToken);
        Process.Start(new ProcessStartInfo(fullPath) { UseShellExecute = true });
    }

    public Task<UpdateState> GetStateAsync(CancellationToken cancellationToken = default) =>
        _stateStore.LoadAsync(cancellationToken);

    public async Task MarkCurrentVersionHealthyAsync(
        SemanticVersion currentVersion,
        CancellationToken cancellationToken = default)
    {
        UpdateState state = await _stateStore.LoadAsync(cancellationToken);
        if (state.Stage != UpdateStage.Installing ||
            string.IsNullOrWhiteSpace(state.Version) ||
            !SemanticVersion.TryParse(state.Version, out SemanticVersion? installedVersion) ||
            installedVersion is null ||
            installedVersion.CompareTo(currentVersion) > 0)
            return;

        await _stateStore.SaveAsync(state with
        {
            Stage = UpdateStage.Completed,
            Error = null
        }, cancellationToken);
    }

    private async Task<byte[]> DownloadSmallAsync(Uri uri, CancellationToken cancellationToken)
    {
        using HttpResponseMessage response = await _httpClient.GetAsync(uri,
            HttpCompletionOption.ResponseHeadersRead, cancellationToken);
        response.EnsureSuccessStatusCode();
        if (response.Content.Headers.ContentLength is > MaximumManifestBytes)
            throw new InvalidDataException("The update metadata is too large.");
        await using Stream stream = await response.Content.ReadAsStreamAsync(cancellationToken);
        using var output = new MemoryStream();
        byte[] buffer = new byte[16 * 1024];
        int read;
        while ((read = await stream.ReadAsync(buffer, cancellationToken)) > 0)
        {
            if (output.Length + read > MaximumManifestBytes)
                throw new InvalidDataException("The update metadata is too large.");
            output.Write(buffer, 0, read);
        }
        return output.ToArray();
    }
}
