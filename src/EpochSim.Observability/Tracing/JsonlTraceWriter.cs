namespace EpochSim.Observability.Tracing;

public sealed class JsonlTraceWriter : IDisposable
{
    private readonly StreamWriter _writer;

    public JsonlTraceWriter(string path, bool append = false)
    {
        _writer = JsonlWriterHelper.CreateWriter(path, append);
    }

    public void Write(in TraceRecord r)
    {
        var detail = r.Detail;

        _writer.Write("{\"t\":");
        JsonlWriterHelper.WriteNumber(_writer, r.Time.Tick);
        _writer.Write(",\"type\":\"");
        JsonlWriterHelper.WriteEscaped(_writer, r.Type);
        _writer.Write("\",\"name\":\"");
        JsonlWriterHelper.WriteEscaped(_writer, r.Name);
        _writer.Write('"');
        _writer.Write(",\"dur\":");
        if (r.DurationTicks is long duration)
            JsonlWriterHelper.WriteNumber(_writer, duration);
        else
            _writer.Write("null");
        _writer.Write(",\"detail\":");
        if (detail is null)
        {
            _writer.Write("null");
        }
        else
        {
            _writer.Write('"');
            JsonlWriterHelper.WriteEscaped(_writer, detail);
            _writer.Write('"');
        }
        _writer.WriteLine("}");
    }

    public void Flush() => _writer.Flush();

    public void Dispose()
    {
        _writer.Flush();
        _writer.Dispose();
    }
}
