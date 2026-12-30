using NUnit.Framework.Interfaces;
using Softly.Exceptions;
using Softly.Logging;
using System.Text;

namespace Softly.NUnit;

/// <summary>Provides reusable NUnit initialization and cleanup for consumers who do not inherit from <see cref="SoftlyNUnitTest"/>.</summary>
public static class SoftlyNUnitLifecycle
{
    private static readonly AsyncLocal<TestLogScope?> CurrentScope = new();

    // NUnit 5 replaces the failure of the test body with an AssertionException from teardown, but keeps both for any other exception.
    private static bool TestAlreadyFailed => TestContext.CurrentContext.Result.Outcome.Status == TestStatus.Failed;

    /// <summary>Starts an isolated Softly log and routes assertion output to the NUnit test output.</summary>
    /// <param name="assertionOptions">Optional pass-output defaults for this test.</param>
    /// <returns>The log associated with the current test.</returns>
    public static BaseLog Initialize(AssertionOptions? assertionOptions = null)
    {
        if (CurrentScope.Value is not null)
        {
            throw new InvalidOperationException("The Softly test log has already been initialized.");
        }

        var scope = TestLogs.BeginScope(new NUnitTextWriter(), assertionOptions);
        CurrentScope.Value = scope;
        return scope.Log;
    }

    /// <summary>
    /// Fails the NUnit test if any soft assertions failed, writes the log file when <see cref="SoftlyLogFiles"/> is enabled,
    /// attaches that file and any files registered with <see cref="BaseLog.AddResultFilePath(string)"/> to the NUnit result, then restores the previous log.
    /// </summary>
    public static void Cleanup()
    {
        var scope = CurrentScope.Value;
        if (scope is null)
        {
            return;
        }

        try
        {
            try
            {
                var path = SoftlyLogFiles.WriteIfEnabled(scope.Log, TestContext.CurrentContext.Test.FullName);
                if (path is not null)
                {
                    TestContext.AddTestAttachment(path);
                }

                foreach (var evidence in scope.Log.GetResultFilePaths().Where(File.Exists))
                {
                    TestContext.AddTestAttachment(evidence);
                }
            } catch (Exception exception) when (scope.Log.FailCount > 0)
            {
                // Assertion failures matter more than a report that could not be written.
                scope.Log.Warning($"The Softly log files could not be written or attached ({exception.GetType().Name}: {exception.Message}).");
            }

            var info = Describe(TestContext.CurrentContext);
            if (scope.Log.FailCount == 0 && info.ErrorMessage is not null)
            {
                scope.Log.WriteBugReport(info);
            }

            try
            {
                scope.Log.ThrowIfFailed(info);
            } catch (SoftlyException exception) when (!TestAlreadyFailed)
            {
                // Assert.Fail would also record the message on the test result, so NUnit would print every failure twice.
                throw new AssertionException(exception.Message);
            }
        } finally
        {
            scope.Dispose();
            CurrentScope.Value = null;
        }
    }

    private static BugReportInfo Describe(TestContext context)
    {
        var method = $"{context.Test.ClassName}.{context.Test.MethodName}";
        return new BugReportInfo
        {
            TestName = context.Test.FullName,
            // The full name of a test case holds its arguments, which a filter would need escaped.
            TestCommand = $"dotnet test --filter \"FullyQualifiedName{(context.Test.FullName == method ? "=" : "~")}{method}\"",
            ErrorMessage = TestAlreadyFailed ? context.Result.Message : null,
            ErrorStackTrace = TestAlreadyFailed ? context.Result.StackTrace : null
        };
    }

    private sealed class NUnitTextWriter : TextWriter
    {
        public override Encoding Encoding => Encoding.UTF8;

        public override void Write(char value) => TestContext.Out.Write(value.ToString());

        public override void Write(string? value) => TestContext.Out.Write(value ?? string.Empty);

        public override void WriteLine() => TestContext.Out.WriteLine(string.Empty);

        public override void WriteLine(string? value) => TestContext.Out.WriteLine(value ?? string.Empty);
    }
}
