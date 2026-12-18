using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json;

namespace AscNet.GameServer;

public static class SentryDispatchHook
{
    public static Action<Exception, string, int, int>? Capture;
    public static Action<Exception, string, int, int, string>? CaptureWithPayload;
    private static readonly ConditionalWeakTable<object, History> Histories = new();
    [ThreadStatic] private static Context? current;
    private sealed class Context(object owner, int id, string name, string request)
    {
        public object Owner = owner;
        public int Id = id;
        public string Name = name;
        public string Request = request;
        public string? Response;
    }
    private sealed class History
    {
        public readonly Queue<string> Entries = new();
        public int Bytes;
    }
    public static void Begin(object owner, int id, string name, byte[]? request, bool authenticated)
    {
        current = null;
        if (!authenticated || name is "LoginRequest" or "ReconnectRequest" or "HandshakeRequest")
        {
            Histories.Remove(owner);
            return;
        }
        try { current = new Context(owner, id, name, SentryPayloadBridge.Read(request)); } catch { }
    }
    public static bool IsActive(object owner, int id) => current is { } context && ReferenceEquals(owner, context.Owner) && context.Id == id;
    public static void Response(object owner, int id, byte[]? response)
    {
        var context = current;
        if (context == null || !ReferenceEquals(owner, context.Owner) || context.Id != id || context.Response != null) return;
        try { context.Response = SentryPayloadBridge.Read(response); } catch { }
    }
    public static void ResponseEnvelope(object owner, int id, byte[] buffer, int envelopeLength, int payloadLength)
    {
        var context = current;
        if (context == null || !ReferenceEquals(owner, context.Owner) || context.Id != id || context.Response != null) return;
        try { context.Response = SentryPayloadBridge.ReadEnvelope(buffer, envelopeLength, payloadLength, id); } catch { }
    }
    public static void End(object owner)
    {
        var context = current;
        current = null;
        if (context == null || !ReferenceEquals(owner, context.Owner)) return;
        try
        {
            string response = context.Response ?? "{\"_unavailable\":true,\"reason\":\"no_response\",\"length\":0}";
            string entry = JsonSerializer.Serialize(new { name = context.Name, request = JsonSerializer.Deserialize<JsonElement>(context.Request), response = JsonSerializer.Deserialize<JsonElement>(response) });
            int size = Encoding.UTF8.GetByteCount(entry);
            if (size > 32759)
            {
                entry = JsonSerializer.Serialize(new { name = context.Name, unavailable = "too_large", length = size });
                size = Encoding.UTF8.GetByteCount(entry);
            }
            History history = Histories.GetValue(owner, _ => new History());
            lock (history)
            {
                while (history.Entries.Count > 0 && (history.Entries.Count >= 8 || history.Bytes + size > 32759))
                    history.Bytes -= Encoding.UTF8.GetByteCount(history.Entries.Dequeue());
                history.Entries.Enqueue(entry);
                history.Bytes += size;
            }
        }
        catch { }
    }
    public static void CaptureForSession(object owner, Exception exception, string name, int id, int length)
    {
        try
        {
            string recent = "[]";
            if (Histories.TryGetValue(owner, out History? history))
                lock (history) recent = "[" + string.Join(",", history.Entries) + "]";
            if (CaptureWithPayload != null) CaptureWithPayload(exception, name, id, length, recent);
            else Capture?.Invoke(exception, name, id, length);
        }
        catch { }
    }
}
