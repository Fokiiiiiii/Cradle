using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace AscNet.GameServer;

public static class SentryPayloadSanitizer
{
    private const int MaxInputBytes = 65536;
    private const int MaxOutputBytes = 16384;
    private const int MaxDepth = 12;
    private const int MaxItems = 64;
    private static readonly Regex SecretKey = new("password|passwd|pwd|token|secret|credential|authorization|cookie|session|bearer|captcha|openid|user|account|player|device|androidid|imei|imsi|oaid|gaid|idfa|email|phone|mobile|address|(^|[^a-z])(id|name)($|[^a-z])|(?:verify|verification|auth|sms|security|challenge)[-_]?code|otp|pin|ticket|api[-_]?key|signature", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Compiled);
    private static readonly HashSet<string> SafeKeys = new(StringComparer.OrdinalIgnoreCase) { "status", "statuscode", "httpstatus", "result", "success", "ok", "method", "region", "platform", "count", "version", "data", "payload", "request", "response", "headers", "body", "nested", "items", "list", "message", "error" };
    private static readonly Regex UnsafeText = new(@"(?i)(bearer\s+\S+|eyJ[A-Za-z0-9_-]+\.[A-Za-z0-9_-]+\.[A-Za-z0-9_-]+|[A-Za-z0-9._%+-]+@[A-Za-z0-9.-]+\.[A-Za-z]{2,}|(?:password|passwd|pwd|token|secret|cookie|authorization|session|credential|otp|phone|email|user[-_]?id|device[-_]?id)\s*[:=]\s*[^\s,;]+)", RegexOptions.CultureInvariant | RegexOptions.Compiled);
    private static readonly HashSet<string> SafeStrings = new(StringComparer.OrdinalIgnoreCase) { "GET", "POST", "PUT", "PATCH", "DELETE", "HEAD", "OPTIONS", "HTTP", "HTTPS", "OK", "ERROR", "FAILED", "SUCCESS", "TRUE", "FALSE", "CN", "TW", "KR", "JP", "EN", "ANDROID", "WINDOWS", "IOS" };

    public static string Sanitize(string? json)
    {
        if (json == null) return "{\"_unavailable\":true,\"reason\":\"missing\",\"length\":0}";
        int size = Encoding.UTF8.GetByteCount(json);
        if (size > MaxInputBytes) return JsonSerializer.Serialize(new { _unavailable = true, reason = "too_large", length = size });
        try
        {
            using JsonDocument document = JsonDocument.Parse(json, new JsonDocumentOptions { MaxDepth = 64 });
            string result = JsonSerializer.Serialize(Filter(document.RootElement, 0, false));
            return Encoding.UTF8.GetByteCount(result) <= MaxOutputBytes ? result : "{\"_truncated\":true}";
        }
        catch (JsonException) { return JsonSerializer.Serialize(new { _unavailable = true, reason = "invalid_json", length = size }); }
    }

    private static object? Filter(JsonElement value, int depth, bool safeNumber)
    {
        if (depth >= MaxDepth) return "[redacted]";
        switch (value.ValueKind)
        {
            case JsonValueKind.Object:
                var map = new Dictionary<string, object?>();
                foreach (JsonProperty property in value.EnumerateObject())
                {
                    if (map.Count >= MaxItems) break;
                    string key = property.Name;
                    if (key.Length > 128 || !Regex.IsMatch(key, "^[A-Za-z0-9_.-]+$")) continue;
                    bool known = SafeKeys.Contains(key);
                    string outputKey = UnsafeText.IsMatch(key) ? "field_" + map.Count : key;
                    map[outputKey] = !known && SecretKey.IsMatch(key) ? "[redacted]" : Filter(property.Value, depth + 1, true);
                }
                return map;
            case JsonValueKind.Array:
                return value.EnumerateArray().Take(MaxItems).Select(item => Filter(item, depth + 1, safeNumber)).ToArray();
            case JsonValueKind.String:
                string text = value.GetString() ?? "";
                if (text.Length > 1024) text = text.Substring(0, 1024);
                return UnsafeText.Replace(text, "[redacted]");
            case JsonValueKind.Number:
                if (value.TryGetInt64(out long integer)) return integer;
                if (value.TryGetDecimal(out decimal number)) return number;
                return "[redacted]";
            case JsonValueKind.True: return true;
            case JsonValueKind.False: return false;
            default: return null;
        }
    }
}
