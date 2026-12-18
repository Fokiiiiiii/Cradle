using Sentry;

if (Environment.GetEnvironmentVariable("SMOKE_PAYLOAD_TEST") == "1")
{
    SentryPayloadSanitizerTest.Run();
    SentryPayloadIntegrationTest.Run();
    return;
}

if (Environment.GetEnvironmentVariable("SMOKE_PAYLOAD_EVENT") == "1")
{
    var owner = new object();
    byte[] request = MessagePack.MessagePackSerializer.Serialize(new Dictionary<string, object> { ["StageId"] = 17, ["token"] = "private-payload-token" });
    byte[] response = MessagePack.MessagePackSerializer.Serialize(new Dictionary<string, int> { ["Code"] = 200 });
    AscNet.GameServer.SentryDispatchHook.Begin(owner, 1, "StageRequest", request, true);
    AscNet.GameServer.SentryDispatchHook.Response(owner, 1, response);
    AscNet.GameServer.SentryDispatchHook.End(owner);
    AscNet.GameServer.SentryDispatchHook.CaptureForSession(owner, new InvalidOperationException("private-payload-error"), "StageRequest", 1, request.Length);
    SentrySdk.FlushAsync(TimeSpan.FromSeconds(10)).GetAwaiter().GetResult();
    return;
}

SentrySdk.ConfigureScope(scope =>
{
    scope.Request.Url = "https://example.invalid/private-request-scope";
    scope.User = new SentryUser { Id = "private-user-scope" };
    scope.SetExtra("scope_secret", "private-extra-scope");
    scope.SetExtra("packet_name", "private-packet-scope");
    scope.SetTag("scope_secret", "private-tag-scope");
});
SentrySdk.AddBreadcrumb("private-breadcrumb-scope");

if (Environment.GetEnvironmentVariable("SMOKE_CRASH") == "1")
    throw new ArgumentException("private-crash-payload");

if (Environment.GetEnvironmentVariable("SMOKE_DEEP") == "1")
{
    Exception deep = new Exception("private-deep-payload");
    for (int index = 0; index < 12; index++) deep = new Exception("private-deep-payload", deep);
    AscNet.GameServer.SentryDispatchHook.Capture!(deep, "LoginRequest", 123, 42);
    SentrySdk.FlushAsync(TimeSpan.FromSeconds(10)).GetAwaiter().GetResult();
    return;
}

try
{
    try
    {
        throw new ArgumentOutOfRangeException("private-inner-payload");
    }
    catch (Exception inner)
    {
        throw new InvalidOperationException("private-password-payload", inner);
    }
}
catch (Exception exception)
{
    AscNet.GameServer.SentryDispatchHook.Capture!(exception, "LoginRequest", 123, 42);
}
Console.WriteLine("[12:00:00.000][ERROR][Smoke]: secret-log-payload");
Console.WriteLine("[12:00:00.000][ERROR][Dispatch][Session]: Failed to invoke handler: name=LoginRequest");
SentrySdk.FlushAsync(TimeSpan.FromSeconds(10)).GetAwaiter().GetResult();
