// Copied into AscNet/ at release build time by the sentry-overlay branch; not part of main.
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.RegularExpressions;
using Sentry;

internal static class SentryOverlay
{
    [ModuleInitializer]
    internal static void Start()
    {
        string? dsn = typeof(SentryOverlay).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>()
            .FirstOrDefault(attribute => attribute.Key == "SentryDsn")?.Value;
        if (string.IsNullOrEmpty(dsn))
            return;
        SentrySdk.Init(options =>
        {
            options.Dsn = dsn;
            options.IsGlobalModeEnabled = true;
        });
        Console.SetOut(new LoggedErrors(Console.Out));
    }

    // The server catches most failures and only logs them, so crash capture alone would miss them.
    // shortcut: matches the logger's "[time][ERROR]..." console line; if that format changes, only crashes are reported.
    private sealed class LoggedErrors(TextWriter inner) : TextWriter
    {
        private static readonly Regex Line = new(@"^\[[\d:.]+\](\[(ERROR|FATAL)\].*)", RegexOptions.Singleline);

        public override Encoding Encoding => inner.Encoding;
        public override void Write(char value) => inner.Write(value);
        public override void Write(string? value) => inner.Write(value);
        public override void Flush() => inner.Flush();

        public override void WriteLine(string? value)
        {
            inner.WriteLine(value);
            if (value != null && Line.Match(value) is { Success: true } match)
                SentrySdk.CaptureMessage(match.Groups[1].Value,
                    match.Groups[2].Value == "FATAL" ? SentryLevel.Fatal : SentryLevel.Error);
        }
    }
}
