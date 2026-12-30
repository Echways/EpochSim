using System.Globalization;
using System.IO.Compression;
using System.Text.Json;
using EpochSim.Kernel.Time;
using EpochSim.Observability.Profiling;
using EpochSim.Observability.Tracing;

public sealed class JsonlWriterTests
{
    [Theory]
    [InlineData(".jsonl")]
    [InlineData(".jsonl.gz")]
    public void WritersRoundTripControlCharactersAndInvariantNumbers(string suffix)
    {
        var root = Directory.CreateTempSubdirectory();
        var original = CultureInfo.CurrentCulture;
        try
        {
            var culture = (CultureInfo)CultureInfo.InvariantCulture.Clone();
            culture.NumberFormat.NegativeSign = "minus";
            CultureInfo.CurrentCulture = culture;

            const string label = "a\0\b\f\u001f\n\"雪";
            var time = new SimTime(long.MinValue);
            var profile = Path.Combine(root.FullName, "profile" + suffix);
            var trace = Path.Combine(root.FullName, "trace" + suffix);
            using (var writer = new JsonlProfileWriter(profile))
                writer.Write(new ProfileRecord(time, label, 42));
            using (var writer = new JsonlTraceWriter(trace))
                writer.Write(new TraceRecord(time, "tick", label, -1, label));

            var entry = Read(profile);
            Assert.Equal(time.Tick, entry.GetProperty("t").GetInt64());
            Assert.Equal(label, entry.GetProperty("system").GetString());
            Assert.Equal(42, entry.GetProperty("elapsed").GetInt64());

            entry = Read(trace);
            Assert.Equal(label, entry.GetProperty("name").GetString());
            Assert.Equal(label, entry.GetProperty("detail").GetString());
            Assert.Equal(-1, entry.GetProperty("dur").GetInt64());
        }
        finally
        {
            CultureInfo.CurrentCulture = original;
            root.Delete(true);
        }
    }

    private static JsonElement Read(string path)
    {
        using var file = File.OpenRead(path);
        using var gzip = path.EndsWith(".gz", StringComparison.Ordinal)
            ? new GZipStream(file, CompressionMode.Decompress)
            : null;
        return JsonSerializer.Deserialize<JsonElement>((Stream?)gzip ?? file);
    }
}
