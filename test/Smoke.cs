using Sentry;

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
