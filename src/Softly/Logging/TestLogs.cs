namespace Softly.Logging;

/// <summary>
/// Provides a base log associated with the current asynchronous execution context.
/// </summary>
public class TestLogs
{
    /// <summary>The environment variable that turns on <see cref="RequireScope"/> when set to <c>true</c> or <c>1</c>.</summary>
    public const string RequireScopeVariable = "SOFTLY_REQUIRE_SCOPE";

    private static readonly AsyncLocal<BaseLog?> CurrentLog = new();
    private static bool? _requireScope;

    /// <summary>
    /// Gets or sets whether assertions made without a test log throw instead of recording to a log that nothing checks.
    /// Defaults to <see langword="false"/> unless the <c>SOFTLY_REQUIRE_SCOPE</c> environment variable is set.
    /// </summary>
    public static bool RequireScope
    {
        get => _requireScope ?? IsVariableEnabled(RequireScopeVariable);
        set => _requireScope = value;
    }

    /// <summary>
    /// Gets or sets the base log associated with the current asynchronous execution context.
    /// </summary>
    public static BaseLog Log
    {
        get
        {
            if (CurrentLog.Value is { } current)
            {
                return current;
            }

            if (RequireScope)
            {
                throw new InvalidOperationException(
                    "A Softly assertion ran without a test log, so its failure would not fail the test. " +
                    "Inherit from the Softly base class for your test framework, or call TestLogs.BeginScope() in setup and ThrowIfFailed() in teardown.");
            }

            return CurrentLog.Value = new BaseLog();
        }
        set => CurrentLog.Value = value ?? throw new ArgumentNullException(nameof(value));
    }

    /// <summary>
    /// Starts an isolated log scope for a test and makes it the current log until disposed.
    /// </summary>
    /// <param name="output">Optional log output writer. Defaults to no console output.</param>
    /// <param name="assertionOptions">Default assertion options for the scope. Defaults to detailed pass output and soft failures.</param>
    /// <returns>A scope that exposes the test log and restores the previous log when disposed.</returns>
    public static TestLogScope BeginScope(TextWriter? output = null, AssertionOptions? assertionOptions = null)
    {
        var previousLog = CurrentLog.Value;
        var log = new BaseLog(output: output ?? TextWriter.Null, assertionOptions: assertionOptions);
        CurrentLog.Value = log;
        return new TestLogScope(log, previousLog);
    }

    internal static bool IsVariableEnabled(string variable)
    {
        var value = Environment.GetEnvironmentVariable(variable);
        return string.Equals(value, "true", StringComparison.OrdinalIgnoreCase) || value == "1";
    }

    internal static BaseLog? Current => CurrentLog.Value;

    internal static void Restore(BaseLog? log) => CurrentLog.Value = log;

    /// <summary>
    /// Initializes a new instance of the <see cref="TestLogs"/> class and sets the current context's log.
    /// </summary>
    /// <param name="baseLog">The base log instance to be used.</param>
    public TestLogs(BaseLog baseLog)
    {
        Log = baseLog;
    }
}
