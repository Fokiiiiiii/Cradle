using System.Text.Json;
using System.Buffers;
using MessagePack;

namespace AscNet.GameServer;

public static class SentryPayloadBridge
{
    public static string Read(byte[]? bytes)
    {
        int length = bytes?.Length ?? 0;
        if (bytes == null || length == 0 || length > 65536) return Unavailable("size", length);
        try
        {
            var reader = new MessagePackReader(bytes);
            var pending = new Stack<int>();
            pending.Push(1);
            int count = 0;
            while (pending.Count > 0)
            {
                int remaining = pending.Pop();
                if (remaining == 0) continue;
                pending.Push(remaining - 1);
                if (++count > 4096 || pending.Count > 16) return Unavailable("complexity", length);
                if (reader.NextMessagePackType == MessagePackType.Array)
                {
                    int n = reader.ReadArrayHeader();
                    if (n > 64) return Unavailable("complexity", length);
                    pending.Push(n);
                }
                else if (reader.NextMessagePackType == MessagePackType.Map)
                {
                    int n = reader.ReadMapHeader();
                    if (n > 64) return Unavailable("complexity", length);
                    pending.Push(n * 2);
                }
                else if (reader.NextMessagePackType == MessagePackType.Binary || reader.NextMessagePackType == MessagePackType.Extension)
                    return Unavailable("binary", length);
                else reader.Skip();
            }
            if (!reader.End) return Unavailable("invalid", length);
            return SentryPayloadSanitizer.Sanitize(MessagePackSerializer.ConvertToJson(bytes));
        }
        catch { return Unavailable("invalid", length); }
    }

    public static string ReadEnvelope(byte[] buffer, int envelopeLength, int payloadLength, int expectedId)
    {
        if (payloadLength < 0) return Unavailable("invalid", payloadLength);
        if (payloadLength > 65536) return Unavailable("size", payloadLength);
        if (envelopeLength < 0 || envelopeLength > buffer.Length) return Unavailable("invalid", payloadLength);
        try
        {
            var reader = new MessagePackReader(new ReadOnlyMemory<byte>(buffer, 0, envelopeLength));
            if (reader.ReadArrayHeader() != 3 || reader.ReadInt32() != expectedId) return Unavailable("invalid", payloadLength);
            reader.Skip();
            var body = reader.ReadBytes();
            if (body == null || body.Value.Length != payloadLength || !reader.End) return Unavailable("invalid", payloadLength);
            return Read(body.Value.ToArray());
        }
        catch { return Unavailable("invalid", payloadLength); }
    }

    private static string Unavailable(string reason, int length) => JsonSerializer.Serialize(new { _unavailable = true, reason, length });
}
