using System.IO;
using System.Windows.Ink;

namespace MathNote.Ink;

/// <summary>Preserves pressure, drawing attributes and eraser geometry in native Windows Ink ISF.</summary>
public static class InkBinarySerializer
{
    public static byte[] Serialize(StrokeCollection strokes)
    {
        using var stream = new MemoryStream();
        strokes.Save(stream);
        return stream.ToArray();
    }

    public static StrokeCollection Deserialize(byte[]? data)
    {
        if (data is null || data.Length == 0) return new StrokeCollection();
        using var stream = new MemoryStream(data, writable: false);
        return new StrokeCollection(stream);
    }
}
