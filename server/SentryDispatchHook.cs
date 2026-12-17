namespace AscNet.GameServer;

public static class SentryDispatchHook
{
    public static Action<Exception, string, int, int>? Capture;
}
