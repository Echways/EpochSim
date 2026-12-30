namespace EpochSim.Observability.Profiling;

public sealed class JsonlProfileWriter : IDisposable
{
    private readonly StreamWriter _writer;

    public JsonlProfileWriter(string path, bool append = false)
    {
        _writer = JsonlWriterHelper.CreateWriter(path, append);
    }

    public void Write(in ProfileRecord r)
    {
        _writer.Write("{\"t\":");
        JsonlWriterHelper.WriteNumber(_writer, r.Time.Tick);
        _writer.Write(",\"system\":\"");
        JsonlWriterHelper.WriteEscaped(_writer, r.SystemName);
        _writer.Write('"');
        _writer.Write(",\"elapsed\":");
        JsonlWriterHelper.WriteNumber(_writer, r.ElapsedStopwatchTicks);
        _writer.WriteLine("}");
    }

    public void Flush() => _writer.Flush();

    public void Dispose()
    {
        _writer.Flush();
        _writer.Dispose();
    }
}
