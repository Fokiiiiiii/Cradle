using System.Diagnostics;
using System.Text;
using System.Text.RegularExpressions;
using System.Reflection;
using System.Runtime.CompilerServices;
using Sentry;
using Sentry.Protocol;

internal static class SentryOverlay
{
    [ModuleInitializer]
    internal static void Start()
    {
        string? dsn = typeof(SentryOverlay).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>()
            .FirstOrDefault(attribute => attribute.Key == "SentryDsn")?.Value;
        if (string.IsNullOrEmpty(dsn)) return;
        SentrySdk.Init(options =>
        {
            options.Dsn = dsn;
            options.IsGlobalModeEnabled = true;
            options.SetBeforeSend((evt, _) =>
            {
                if (evt.Tags.ContainsKey("safe_dispatch"))
                {
                    var clean = new SentryEvent { Level = evt.Level, SentryExceptions = evt.SentryExceptions };
                    if (evt.SentryExceptions is null || !evt.SentryExceptions.Any()) clean.Message = "Server logged an error";
                    foreach (string key in evt.SentryExceptions is not null && evt.SentryExceptions.Any() ? new[] { "packet_name", "packet_id", "payload_length", "recent_packets" } : Array.Empty<string>())
                    {
                        if (evt.Extra.TryGetValue(key, out var value)) clean.SetExtra(key, value);
                    }
                    CopyRelease(evt, clean);
                    return clean;
                }
                if (evt.Exception is not { } exception) return null;
                var safe = SafeEvent(exception);
                CopyRelease(evt, safe);
                return safe;
            });
        });
        AscNet.GameServer.SentryDispatchHook.Capture = Capture;
        AscNet.GameServer.SentryDispatchHook.CaptureWithPayload = CaptureWithPayload;
        Console.SetOut(new SafeErrors(Console.Out));
    }

    private static string? ServerRevision()
    {
        try
        {
            using var file = File.OpenRead(Path.Combine(AppContext.BaseDirectory, "server-revision"));
            Span<byte> buffer = stackalloc byte[43];
            int count = 0;
            while (count < buffer.Length)
            {
                int read = file.Read(buffer[count..]);
                if (read == 0) break;
                count += read;
            }
            if (count == 41 && buffer[40] == (byte)'\n') count = 40;
            else if (count == 42 && buffer[40] == (byte)'\r' && buffer[41] == (byte)'\n') count = 40;
            if (count != 40) return null;
            for (int i = 0; i < 40; i++)
                if (!(buffer[i] >= (byte)'0' && buffer[i] <= (byte)'9') && !(buffer[i] >= (byte)'a' && buffer[i] <= (byte)'f')) return null;
            return Encoding.ASCII.GetString(buffer[..40]);
        }
        catch (IOException) { return null; }
        catch (UnauthorizedAccessException) { return null; }
    }

    private static void CopyRelease(SentryEvent source, SentryEvent target)
    {
        if (ServerRevision() is { } revision) target.Release = revision;
        else if (source.Release is { } release && Regex.IsMatch(release, @"\A[A-Za-z0-9._-]{1,128}\z")) target.Release = release;
        if (source.Environment is { } environment && Regex.IsMatch(environment, @"\A[A-Za-z0-9._-]{1,64}\z")) target.Environment = environment;
    }

    internal static void Capture(Exception exception, string name, int id, int length)
    {
        try
        {
            var evt = SafeEvent(exception);
            evt.SetExtra("packet_name", name);
            evt.SetExtra("packet_id", id);
            evt.SetExtra("payload_length", length);
            SentrySdk.CaptureEvent(evt);
        }
        catch { }
    }

    private static void CaptureWithPayload(Exception exception, string name, int id, int length, string recent)
    {
        try
        {
            var evt = SafeEvent(exception);
            evt.SetExtra("packet_name", name);
            evt.SetExtra("packet_id", id);
            evt.SetExtra("payload_length", length);
            evt.SetExtra("recent_packets", recent);
            SentrySdk.CaptureEvent(evt);
        }
        catch { }
    }

    private static SentryEvent SafeEvent(Exception exception)
    {
            var exceptions = new List<SentryException>();
            for (Exception? current = exception; current is not null && exceptions.Count < 8; current = current.InnerException)
            {
                var frames = new StackTrace(current, true).GetFrames().Take(128).Reverse().Select(frame =>
                {
                    var method = frame.GetMethod();
                    return new SentryStackFrame
                    {
                        FileName = Path.GetFileName(frame.GetFileName()),
                        Function = method?.Name,
                        Module = method?.DeclaringType?.FullName,
                        LineNumber = frame.GetFileLineNumber() is var line && line > 0 ? line : null
                    };
                }).ToArray();
                exceptions.Add(new SentryException { Type = current.GetType().FullName, Stacktrace = new SentryStackTrace { Frames = frames } });
            }
            exceptions.Reverse();
            var evt = new SentryEvent
            {
                Level = SentryLevel.Error,
                SentryExceptions = exceptions
            };
            evt.SetTag("safe_dispatch", "1");
            return evt;
    }
    private sealed class SafeErrors(TextWriter inner) : TextWriter
    {
        private static readonly Regex Line = new(@"^\[[\d:.]+\]\[(ERROR|FATAL)\]", RegexOptions.CultureInvariant);
        public override Encoding Encoding => inner.Encoding;
        public override void Write(char value) => inner.Write(value);
        public override void Write(string? value) => inner.Write(value);
        public override void Flush() => inner.Flush();
        public override void WriteLine(string? value)
        {
            inner.WriteLine(value);
            if (value is null) return;
            var match = Line.Match(value);
            if (!match.Success || Regex.IsMatch(value, @"^\[[\d:.]+\]\[ERROR\](?:\[[A-Za-z0-9_.]+\]){1,2}: Failed to invoke handler: name=")) return;
            try
            {
                var evt = new SentryEvent { Level = match.Groups[1].Value == "FATAL" ? SentryLevel.Fatal : SentryLevel.Error,
                    Message = "Server logged an error" };
                evt.SetTag("safe_dispatch", "1");
                SentrySdk.CaptureEvent(evt);
            }
            catch { }
        }
    }

}
