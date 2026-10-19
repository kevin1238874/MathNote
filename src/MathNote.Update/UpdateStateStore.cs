using System.Text.Json;

namespace MathNote.Update;

public enum UpdateStage
{
    Idle,
    Discovered,
    Downloading,
    Verified,
    AwaitingConsent,
    Installing,
    Completed,
    Failed
}

public sealed record UpdateState
{
    public UpdateStage Stage { get; init; }
    public string? Version { get; init; }
    public string? InstallerPath { get; init; }
    public string? Error { get; init; }
    public DateTimeOffset UpdatedUtc { get; init; } = DateTimeOffset.UtcNow;
}

public sealed class UpdateStateStore(string statePath)
{
    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web) { WriteIndented = true };

    public async Task<UpdateState> LoadAsync(CancellationToken cancellationToken = default)
    {
        if (!File.Exists(statePath)) return new UpdateState { Stage = UpdateStage.Idle };
        try
        {
            await using var stream = File.OpenRead(statePath);
            return await JsonSerializer.DeserializeAsync<UpdateState>(stream, Options, cancellationToken) ??
                   new UpdateState { Stage = UpdateStage.Idle };
        }
        catch (Exception exception) when (exception is IOException or JsonException)
        {
            return new UpdateState { Stage = UpdateStage.Failed, Error = "The previous update state was damaged." };
        }
    }

    public async Task SaveAsync(UpdateState state, CancellationToken cancellationToken = default)
    {
        string directory = Path.GetDirectoryName(statePath) ?? throw new InvalidOperationException("Missing update directory.");
        Directory.CreateDirectory(directory);
        string temporary = statePath + $".{Guid.NewGuid():N}.tmp";
        try
        {
            await using (var stream = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write,
                             FileShare.None, 81920, FileOptions.Asynchronous | FileOptions.WriteThrough))
            {
                await JsonSerializer.SerializeAsync(stream, state with { UpdatedUtc = DateTimeOffset.UtcNow },
                    Options, cancellationToken);
                await stream.FlushAsync(cancellationToken);
                stream.Flush(true);
            }
            File.Move(temporary, statePath, overwrite: true);
        }
        finally
        {
            if (File.Exists(temporary)) File.Delete(temporary);
        }
    }
}
