namespace Softly.MSTest;

/// <summary>
/// Provides MSTest integration for Softly log aggregation.
/// </summary>
public static class BaseLogMSTestExtensions
{
    /// <summary>
    /// Fails the current MSTest when the log contains one or more failed soft assertions.
    /// </summary>
    /// <param name="log">The log containing assertion results.</param>
    public static void AssertAll(this BaseLog log) => FailIfThrown(log, static log => log.ThrowIfFailed());

    /// <summary>
    /// Fails the current MSTest when the log contains one or more failed soft assertions, with a bug report that names the test.
    /// </summary>
    /// <param name="log">The log containing assertion results.</param>
    /// <param name="info">What is known about the test.</param>
    public static void AssertAll(this BaseLog log, BugReportInfo info) => FailIfThrown(log, log => log.ThrowIfFailed(info));

    private static void FailIfThrown(BaseLog log, Action<BaseLog> throwIfFailed)
    {
#if NET6_0_OR_GREATER
        ArgumentNullException.ThrowIfNull(log);
#else
        if (log is null)
        {
            throw new ArgumentNullException(nameof(log));
        }
#endif

        try
        {
            throwIfFailed(log);
        } catch (SoftlyException exception)
        {
            Assert.Fail(exception.Message);
        }
    }
}
