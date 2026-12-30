namespace Softly.MSTest;

/// <summary>Provides reusable MSTest initialization and cleanup for consumers who do not inherit from <see cref="SoftlyMSTest"/>.</summary>
public static class SoftlyMSTestLifecycle
{
    private static readonly AsyncLocal<TestLogScope?> CurrentScope = new();
    private static readonly AsyncLocal<TestContext?> CurrentContext = new();

    /// <summary>Starts an isolated Softly log and routes assertion output to the MSTest result.</summary>
    /// <param name="testContext">The current MSTest context.</param>
    /// <param name="assertionOptions">Optional pass-output defaults for this test.</param>
    /// <returns>The log associated with the current test.</returns>
    public static BaseLog Initialize(TestContext testContext, AssertionOptions? assertionOptions = null)
    {
#if NET6_0_OR_GREATER
        ArgumentNullException.ThrowIfNull(testContext);
#else
        if (testContext is null)
        {
            throw new ArgumentNullException(nameof(testContext));
        }
#endif

        if (CurrentScope.Value is not null)
        {
            throw new InvalidOperationException("The Softly test log has already been initialized.");
        }

        var scope = TestLogs.BeginScope(new TestContextTextWriter(testContext), assertionOptions);
        CurrentScope.Value = scope;
        CurrentContext.Value = testContext;
        return scope.Log;
    }

    /// <summary>
    /// Fails the MSTest if any soft assertions failed, writes the log file when <see cref="SoftlyLogFiles"/> is enabled,
    /// attaches that file and any files registered with <see cref="BaseLog.AddResultFilePath(string)"/> to the MSTest result, then restores the previous log.
    /// </summary>
    /// <param name="testContext">The current MSTest context, used to name and attach the log file. Optional.</param>
    public static void Cleanup(TestContext? testContext = null)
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
                var path = SoftlyLogFiles.WriteIfEnabled(scope.Log, testContext?.TestDisplayName);
                if (path is not null)
                {
                    testContext?.AddResultFile(path);
                }

                foreach (var evidence in scope.Log.GetResultFilePaths().Where(File.Exists))
                {
                    testContext?.AddResultFile(evidence);
                }
            } catch (Exception exception) when (scope.Log.FailCount > 0)
            {
                // Assertion failures matter more than a report that could not be written.
                scope.Log.Warning($"The Softly log files could not be written or attached ({exception.GetType().Name}: {exception.Message}).");
            }

            var info = Describe(testContext ?? CurrentContext.Value);
            if (scope.Log.FailCount > 0)
            {
                scope.Log.AssertAll(info);
            } else if (info.ErrorMessage is not null)
            {
                scope.Log.WriteBugReport(info);
            }
        } finally
        {
            scope.Dispose();
            CurrentScope.Value = null;
            CurrentContext.Value = null;
        }
    }

    private static BugReportInfo Describe(TestContext? testContext)
    {
        if (testContext is null)
        {
            return new BugReportInfo();
        }

        var method = $"{testContext.FullyQualifiedTestClassName}.{testContext.TestName}";
        var name = testContext.TestDisplayName;
        var error = testContext.CurrentTestOutcome is UnitTestOutcome.Failed or UnitTestOutcome.Error or UnitTestOutcome.Timeout ? testContext.TestException : null;
        return new BugReportInfo
        {
            // The display name of a data row holds its values, usually after the name of the method.
            TestName = string.IsNullOrEmpty(name) || name == testContext.TestName ? method
                : name!.StartsWith(testContext.TestName!, StringComparison.Ordinal) ? $"{testContext.FullyQualifiedTestClassName}.{name}"
                : $"{method} ({name})",
            TestCommand = $"dotnet test --filter \"FullyQualifiedName={method}\"",
            ErrorMessage = error is null ? null : $"{error.GetType().Name}: {error.Message}",
            ErrorStackTrace = error?.StackTrace
        };
    }

    private sealed class TestContextTextWriter(TestContext testContext) : TextWriter
    {
        public override Encoding Encoding => Encoding.UTF8;

        public override void Write(char value) => testContext.Write(value.ToString());

        public override void Write(string? value) => testContext.Write(value ?? string.Empty);

        public override void WriteLine() => testContext.WriteLine(string.Empty);

        public override void WriteLine(string? value) => testContext.WriteLine(value ?? string.Empty);
    }
}
