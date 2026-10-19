namespace MathNote.Infrastructure;

public enum StorageCommitPoint
{
    TemporaryPackageFlushed,
    TemporaryPackageValidated,
    PrimaryPackageReplaced,
    MetadataIndexUpdated
}

public interface IStorageFaultInjector
{
    void ThrowIfRequested(StorageCommitPoint point, Guid documentId);
}

public sealed record NoteRecoveryNotice(
    Guid DocumentId,
    string RecoveredFrom,
    string? QuarantinedPackage,
    DateTimeOffset RecoveredUtc);
