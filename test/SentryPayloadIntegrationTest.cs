using System.Buffers;
using AscNet.GameServer;
using MessagePack;
using System.Text.Json;
using System.Text;

public static class SentryPayloadIntegrationTest
{
    public static void Run()
    {
        var first = new object(); var second = new object(); int calls = 0; string? captured = null;
        SentryDispatchHook.CaptureWithPayload = (ex, name, id, length, recent) => { calls++; captured = recent; };
        byte[] req = MessagePackSerializer.Serialize(new Dictionary<string, object> { ["StageId"] = 17, ["token"] = "s3cr3t" });
        byte[] res = MessagePackSerializer.Serialize(new Dictionary<string, int> { ["Code"] = 200 });
        SentryDispatchHook.Begin(first, 1, "LoginRequest", req, true);
        if (SentryDispatchHook.IsActive(first, 1)) throw new Exception("login captured");
        SentryDispatchHook.Begin(first, 1, "StageRequest", req, false);
        if (SentryDispatchHook.IsActive(first, 1)) throw new Exception("pre-auth captured");
        SentryDispatchHook.Begin(first, 1, "StageRequest", req, true);
        SentryDispatchHook.Response(second, 1, res);
        var writerBuffer = new ArrayBufferWriter<byte>();
        var writer = new MessagePackWriter(writerBuffer);
        writer.WriteArrayHeader(3); writer.Write(1); writer.Write("StageResponse"); writer.Write(res.AsSpan()); writer.Flush();
        byte[] envelope = writerBuffer.WrittenSpan.ToArray();
        SentryDispatchHook.ResponseEnvelope(first, 1, envelope, envelope.Length, res.Length);
        SentryDispatchHook.End(first);
        if (calls != 0) throw new Exception("normal request sent event");
        SentryDispatchHook.CaptureForSession(second, new Exception(), "X", 1, 0);
        if (captured != "[]") throw new Exception("session cross-talk");
        SentryDispatchHook.CaptureForSession(first, new Exception(), "X", 1, 0);
        if (captured == null || captured.Contains("s3cr3t") || !captured.Contains("StageId") || !captured.Contains("Code")) throw new Exception("wrong payload");
        for (int i = 0; i < 12; i++) { SentryDispatchHook.Begin(first, i, "StageRequest", req, true); SentryDispatchHook.End(first); }
        SentryDispatchHook.CaptureForSession(first, new Exception(), "X", 1, 0);
        if (JsonDocument.Parse(captured!).RootElement.GetArrayLength() != 8 || Encoding.UTF8.GetByteCount(captured!) > 32768 || !captured!.Contains("no_response")) throw new Exception("ring limit");
        if (!SentryPayloadBridge.ReadEnvelope(envelope, envelope.Length, 65537, 1).Contains("size")) throw new Exception("oversize accepted");
        if (!SentryPayloadBridge.ReadEnvelope(envelope, envelope.Length, res.Length, 2).Contains("invalid")) throw new Exception("wrong response id accepted");
        if (!SentryPayloadBridge.Read(new byte[] { 0xc4, 0x01, 0x41 }).Contains("binary")) throw new Exception("binary accepted");
        Console.WriteLine("PASS");
    }
}
