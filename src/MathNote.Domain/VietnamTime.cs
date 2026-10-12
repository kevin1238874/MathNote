using System.Globalization;

namespace MathNote.Domain;

/// <summary>
/// Presentation clock for MathNote's Vietnamese locale. Persisted timestamps remain UTC,
/// while names and UI timestamps use Hanoi time (UTC+07:00, with no daylight saving time).
/// </summary>
public static class VietnamTime
{
    public static readonly TimeSpan HanoiOffset = TimeSpan.FromHours(7);

    public static DateTimeOffset Now => ToHanoi(DateTimeOffset.UtcNow);

    public static DateTimeOffset ToHanoi(DateTimeOffset timestamp) =>
        timestamp.ToUniversalTime().ToOffset(HanoiOffset);

    public static string Format(DateTimeOffset timestamp) =>
        ToHanoi(timestamp).ToString("dd/MM/yyyy HH:mm", CultureInfo.InvariantCulture);

    public static string NotebookTitle(DateTimeOffset createdUtc) => Format(createdUtc);
}
