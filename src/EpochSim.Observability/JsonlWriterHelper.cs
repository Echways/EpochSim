using System.Globalization;
using System.IO.Compression;
using System.Text;
using System.Text.Encodings.Web;

namespace EpochSim.Observability;

internal static class JsonlWriterHelper
{
    internal static StreamWriter CreateWriter(string path, bool append)
    {
        var fileStream = new FileStream(path, append ? FileMode.Append : FileMode.Create, FileAccess.Write, FileShare.Read);
        Stream stream = fileStream;
        if (path.EndsWith(".gz", StringComparison.OrdinalIgnoreCase))
            stream = new GZipStream(fileStream, CompressionLevel.Optimal);

        return new StreamWriter(stream, new UTF8Encoding(false));
    }

    internal static void WriteEscaped(TextWriter writer, string value)
    {
        if (string.IsNullOrEmpty(value)) return;
        JavaScriptEncoder.Default.Encode(writer, value, 0, value.Length);
    }

    internal static void WriteNumber(TextWriter writer, long value)
    {
        Span<char> buffer = stackalloc char[20];
        if (!value.TryFormat(buffer, out var written, provider: CultureInfo.InvariantCulture))
            throw new InvalidOperationException("Could not format JSON number.");

        writer.Write(buffer[..written]);
    }
}
