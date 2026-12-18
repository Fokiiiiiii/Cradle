using System.Text.Json;
using AscNet.GameServer;

public static class SentryPayloadSanitizerTest
{
    public static void Run()
    {
        string input = "{\"password\":\"secret-one\",\"token\":\"secret-two\",\"cookie\":\"secret-three\",\"userId\":1234,\"nested\":[{\"session_id\":\"secret-four\",\"unknown\":\"Bearer secret-five\",\"status\":200,\"ok\":true,\"method\":\"POST\"}]}";
        string safe = SentryPayloadSanitizer.Sanitize(input);
        foreach (string secret in new[] { "secret-one", "secret-two", "secret-three", "secret-four", "secret-five", "1234" })
            if (safe.Contains(secret)) throw new Exception("Sensitive field leaked");
        using var document = JsonDocument.Parse(safe);
        var nested = document.RootElement.GetProperty("nested")[0];
        if (nested.GetProperty("status").GetInt32() != 200 || !nested.GetProperty("ok").GetBoolean() || nested.GetProperty("method").GetString() != "POST") throw new Exception("Safe types lost");
        using var game = JsonDocument.Parse(SentryPayloadSanitizer.Sanitize("{\"StageId\":12,\"ItemId\":34,\"Code\":200,\"PlayerId\":42,\"description\":\"Normal gameplay\"}"));
        if (game.RootElement.GetProperty("StageId").GetInt32() != 12 || game.RootElement.GetProperty("ItemId").GetInt32() != 34 || game.RootElement.GetProperty("Code").GetInt32() != 200 || game.RootElement.GetProperty("PlayerId").GetString() != "[redacted]" || game.RootElement.GetProperty("description").GetString() != "Normal gameplay") throw new Exception("Game fields or redaction failed");
        if (!SentryPayloadSanitizer.Sanitize(new string('a', 65537)).Contains("_unavailable")) throw new Exception("Input limit failed");
        if (!SentryPayloadSanitizer.Sanitize("{broken").Contains("_unavailable")) throw new Exception("Invalid JSON accepted");
    }
}
