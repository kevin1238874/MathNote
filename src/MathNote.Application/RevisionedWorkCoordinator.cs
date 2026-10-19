namespace MathNote.Application;

/// <summary>
/// Owns a latest-wins background operation. Superseded work is cancelled and a completed result
/// is published only when its captured document revision is still current.
/// </summary>
public sealed class RevisionedWorkCoordinator : IDisposable
{
    private readonly object _gate = new();
    private CancellationTokenSource? _current;
    private bool _disposed;

    public async Task<bool> RunLatestAsync<T>(
        long revision,
        Func<CancellationToken, Task<T>> work,
        Func<long, bool> isCurrentRevision,
        Action<T> publish,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(work);
        ArgumentNullException.ThrowIfNull(isCurrentRevision);
        ArgumentNullException.ThrowIfNull(publish);
        CancellationTokenSource owner;
        lock (_gate)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            _current?.Cancel();
            _current?.Dispose();
            _current = owner = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        }

        try
        {
            T result = await Task.Run(() => work(owner.Token), owner.Token).ConfigureAwait(false);
            owner.Token.ThrowIfCancellationRequested();
            if (!isCurrentRevision(revision)) return false;
            publish(result);
            return true;
        }
        catch (OperationCanceledException) when (owner.IsCancellationRequested)
        {
            return false;
        }
        finally
        {
            lock (_gate)
            {
                if (ReferenceEquals(_current, owner)) _current = null;
            }
            owner.Dispose();
        }
    }

    public void Cancel()
    {
        lock (_gate) _current?.Cancel();
    }

    public void Dispose()
    {
        lock (_gate)
        {
            if (_disposed) return;
            _disposed = true;
            _current?.Cancel();
            _current?.Dispose();
            _current = null;
        }
    }
}
