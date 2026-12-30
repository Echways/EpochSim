using System.Text.Json;

namespace EpochSim.Serialization.Snapshots;

public static class SnapshotReader
{
    public static SnapshotFile Read(string path)
    {
        try
        {
            using var stream = File.OpenRead(path);
            using var document = JsonDocument.Parse(stream);
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object ||
                !root.TryGetProperty("t", out var time) ||
                time.ValueKind != JsonValueKind.Number || !time.TryGetInt64(out var tick))
                throw new FormatException("Snapshot requires an integer tick.");
            if (!root.TryGetProperty("state", out var state))
                throw new FormatException("Missing snapshot state.");

            return new SnapshotFile(tick, state.GetRawText());
        }
        catch (JsonException ex)
        {
            throw new FormatException("Invalid snapshot JSON.", ex);
        }
    }
}
