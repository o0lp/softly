namespace Softly.Logging;

/// <summary>
/// Provides base logging functionality for automation, including log entry management, output, and reporting.
/// </summary>
public class BaseLog
{
    private static readonly char[] NewLineSeparator = ['\n'];
    private readonly object _logEntriesLock = new();
    private readonly List<BaseConsoleLog> _logEntries;
    private readonly object _assertionNumberLock = new();
    private int _assertionCount;
    private readonly object _outputLock = new();
    private readonly TextWriter _output;
    private readonly object _resultFilePathsLock = new();
    private readonly HashSet<string> _resultFilePaths = new(StringComparer.OrdinalIgnoreCase);

    private readonly object _reportLock = new();
    private readonly List<string> _steps = [];
    private readonly List<(string Title, Func<string?> Content)> _reportSections = [];

    /// <summary>
    /// Initializes a new log with optional initial entries and output writer.
    /// </summary>
    /// <param name="logEntries">Initial entries to copy into the log.</param>
    /// <param name="output">The writer for console-style log output. Defaults to <see cref="Console.Out"/>.</param>
    /// <param name="assertionOptions">Default options for assertions recorded by this log.</param>
    public BaseLog(IEnumerable<BaseConsoleLog>? logEntries = null, TextWriter? output = null, AssertionOptions? assertionOptions = null)
    {
        _logEntries = logEntries is null ? [] : [.. logEntries];
        _assertionCount = _logEntries.Count(entry => entry.IsAssertion);
        _output = output ?? Console.Out;
        AssertionOptions = assertionOptions ?? AssertionOptions.Default;
    }

    /// <summary>Gets the default assertion options for this log.</summary>
    public AssertionOptions AssertionOptions { get; }

    /// <summary>
    /// Gets a thread-safe snapshot of the log entries.
    /// </summary>
    public IReadOnlyList<BaseConsoleLog> LogEntries
    {
        get
        {
            lock (_logEntriesLock)
            {
                return [.. _logEntries];
            }
        }
    }

    /// <summary>
    /// Retrieves the list of log entries.
    /// </summary>
    /// <returns>List of <see cref="BaseConsoleLog"/> objects.</returns>
    public List<BaseConsoleLog> GetLogEntries()
    {
        return [.. LogEntries];
    }

    /// <summary>
    /// Registers a result file path for later test result attachment.
    /// </summary>
    /// <param name="path">The artifact file path to register.</param>
    public void AddResultFilePath(string path)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            return;
        }

        lock (_resultFilePathsLock)
        {
            _resultFilePaths.Add(path);
        }
    }

    /// <summary>
    /// Gets a snapshot of registered result file paths.
    /// </summary>
    /// <returns>A list of registered result file paths.</returns>
    public List<string> GetResultFilePaths()
    {
        lock (_resultFilePathsLock)
        {
            return [.. _resultFilePaths];
        }
    }

    /// <summary>
    /// Clears all registered result file paths.
    /// </summary>
    public void ClearResultFilePaths()
    {
        lock (_resultFilePathsLock)
        {
            _resultFilePaths.Clear();
        }
    }

    /// <summary>
    /// Writes a full text report to a timestamped file in the configured output directory (synchronous).
    /// See <see cref="SoftlyLogFiles"/> for directory configuration.
    /// </summary>
    public void DisposeBaseLog(bool enableOutputLogs)
    {
        if (enableOutputLogs)
        {
            SoftlyLogFiles.Write(this);
        } else
        {
            Console.WriteLine("Output logs are disabled. Set SOFTLY_ENABLE_OUTPUT_LOGS to true or pass true to enable output logs.");
        }
    }

    /// <summary>
    /// Writes a full text report to a timestamped file in the configured output directory (asynchronous).
    /// See <see cref="SoftlyLogFiles"/> for directory configuration.
    /// </summary>
    public async Task DisposeBaseLogAsync(bool enableOutputLogs)
    {
        if (enableOutputLogs)
        {
            await SoftlyLogFiles.WriteAsync(this).ConfigureAwait(false);
        } else
        {
            Console.WriteLine("Output logs are disabled. Set SOFTLY_ENABLE_OUTPUT_LOGS to true or pass true to enable output logs.");
        }
    }

    /// <summary>
    /// Formats the whole log as a human-readable report using <see cref="SoftlyLogFiles.Formatter"/>.
    /// </summary>
    /// <param name="testName">The test name to include in the report header.</param>
    /// <returns>The report text.</returns>
    public string ToReport(string? testName = null) => SoftlyLogFiles.Formatter.Format(this, testName);

    /// <summary>
    /// Writes specified content to a file at a given path.
    /// </summary>
    /// <param name="path">The directory path.</param>
    /// <param name="fileName">The name of the file.</param>
    /// <param name="content">The content to write.</param>
    public static void DisposeBaseLog(string path, string fileName, string content)
    {
        File.WriteAllText(Path.Combine(path, fileName), content);
    }

    /// <summary>
    /// Gets the total count of log entries.
    /// </summary>
    public int Count => LogEntries.Count;

    /// <summary>
    /// Gets the number of failed assertions in the log.
    /// </summary>
    public int FailCount => LogEntries.Count(entry => entry.LogLevel == LogLevel.Fail);

    /// <summary>
    /// Gets the number of passing assertions in the log.
    /// </summary>
    public int PassCount => LogEntries.Count(entry => entry.IsAssertion && entry.LogLevel == LogLevel.Pass);

    /// <summary>
    /// Gets the number of failed assertions in the log.
    /// </summary>
    public int AssertionFailCount => LogEntries.Count(entry => entry.IsAssertion && entry.LogLevel == LogLevel.Fail);

    /// <summary>
    /// Returns and writes the assertion summary, then removes assertion entries so the next summary starts fresh.
    /// </summary>
    /// <returns>The counts of passing and failing assertions.</returns>
    public AssertionSummary TakeAssertionSummary()
    {
        AssertionSummary summary;
        lock (_logEntriesLock)
        {
            var passed = _logEntries.Count(entry => entry.IsAssertion && entry.LogLevel == LogLevel.Pass);
            var failed = _logEntries.Count(entry => entry.IsAssertion && entry.LogLevel == LogLevel.Fail);
            summary = new AssertionSummary(passed, failed);
            _logEntries.RemoveAll(entry => entry.IsAssertion);
        }

        WriteLine($"[SUMMARY] {summary.Passed} passed, {summary.Failed} failed ({summary.Total} total).", false);
        return summary;
    }

    /// <summary>
    /// Throws a <see cref="SoftlyException"/> containing every recorded failure.
    /// Call this once at the end of a test to make accumulated soft failures fail the test.
    /// </summary>
    /// <exception cref="SoftlyException">The log contains one or more failed assertions.</exception>
    /// <remarks>The message is a short list of the failures, or a <see cref="BugReport"/> when <see cref="BugReport.Enabled"/> or its environment variable asks for it.</remarks>
    public void ThrowIfFailed() => ThrowIfFailed(new BugReportInfo(), BugReport.IsRequested);

    /// <summary>
    /// Throws a <see cref="SoftlyException"/> containing every recorded failure, with a <see cref="BugReport"/> as its message.
    /// Test framework integrations call this once at the end of a test.
    /// </summary>
    /// <param name="info">What the test framework knows about the test.</param>
    /// <exception cref="SoftlyException">The log contains one or more failed assertions.</exception>
    public void ThrowIfFailed(BugReportInfo info)
    {
        Guard.ThrowIfNull(info);
        ThrowIfFailed(info, BugReport.IsEnabled);
    }

    private void ThrowIfFailed(BugReportInfo info, bool asBugReport)
    {
        var failures = LogEntries.Where(entry => entry.LogLevel == LogLevel.Fail).ToArray();
        if (failures.Length > 0)
        {
            throw asBugReport
                ? new SoftlyException(failures, BugReport.Publish(this, info))
                : new SoftlyException(failures);
        }
    }

    /// <summary>
    /// Writes a <see cref="BugReport"/> to the output for a test that failed without a failed Softly assertion, such as by an exception.
    /// Does nothing when bug reports are turned off.
    /// </summary>
    /// <param name="info">What the test framework knows about the test and its error.</param>
    public void WriteBugReport(BugReportInfo info)
    {
        Guard.ThrowIfNull(info);
        if (BugReport.IsEnabled)
        {
            WriteLine(BugReport.Publish(this, info), false);
        }
    }

    /// <summary>
    /// Records what the test does next, in words that somebody else can follow. The steps are in the log, and in the bug report when the test fails.
    /// </summary>
    /// <param name="description">The step, for example <c>Add two chairs to the cart</c>.</param>
    public void Step(string description)
    {
        Guard.ThrowIfNullOrEmpty(description);
        var step = LogSanitizer.Apply(description, AssertionOptions, Warning)!.Replace("\r", string.Empty).Replace('\n', ' ');
        int number;
        lock (_reportLock)
        {
            _steps.Add(step);
            number = _steps.Count;
        }

        WriteLine($"[STEP {number.ToString(CultureInfo.InvariantCulture)}] {step}");
    }

    /// <summary>Gets a snapshot of the steps recorded with <see cref="Step(string)"/>.</summary>
    /// <returns>The steps in the order in which they were recorded.</returns>
    public List<string> GetSteps()
    {
        lock (_reportLock)
        {
            return [.. _steps];
        }
    }

    /// <summary>
    /// Adds evidence to the bug report of this test, such as the last response or the text on a page. It is only read when the test fails.
    /// </summary>
    /// <param name="title">The heading of the section.</param>
    /// <param name="content">Gets the text. Secrets in it are masked as in the rest of the log. <see langword="null"/> or an empty text leaves the section out.</param>
    public void AddReportSection(string title, Func<string?> content)
    {
        Guard.ThrowIfNullOrEmpty(title);
        Guard.ThrowIfNull(content);
        lock (_reportLock)
        {
            _reportSections.Add((title, content));
        }
    }

    internal List<(string Title, string Content)> ReadReportSections()
    {
        (string Title, Func<string?> Content)[] sections;
        lock (_reportLock)
        {
            sections = [.. _reportSections];
        }

        return [.. sections.Select(section => (section.Title, Read(section.Content)))];

        string Read(Func<string?> content)
        {
            try
            {
                return (LogSanitizer.Apply(content(), AssertionOptions, Warning) ?? string.Empty).Trim();
            } catch (Exception exception)
            {
                return $"This part could not be read ({exception.GetType().Name}).";
            }
        }
    }

    private void AddEntry(BaseConsoleLog entry)
    {
        lock (_logEntriesLock)
        {
            _logEntries.Add(entry);
        }
    }

    /// <summary>
    /// Gets the count of log entries with the "Info" log level.
    /// </summary>
    public int InfoCount
    {
        get { return LogEntries.Count(logRecord => logRecord.LogLevel == LogLevel.Info); }
    }

    /// <summary>
    /// Gets the count of log entries with the "Error" log level.
    /// </summary>
    public int ErrorCount
    {
        get { return LogEntries.Count(logRecord => logRecord.LogLevel == LogLevel.Error); }
    }

    /// <summary>
    /// Gets the count of log entries with the "Warning" log level.
    /// </summary>
    public int WarningCount
    {
        get { return LogEntries.Count(logRecord => logRecord.LogLevel == LogLevel.Warning); }
    }

    /// <summary>
    /// Writes a message to the console and optionally adds it to log entries.
    /// </summary>
    /// <param name="message">The message to write.</param>
    /// <param name="addToLogEntries">Whether to add the message to log entries.</param>
    public void Write(string message, bool addToLogEntries = true)
    {
        if (addToLogEntries)
        {
            AddEntry(new BaseConsoleLog(message));
        }
        lock (_outputLock)
        {
            _output.Write(message);
        }
    }

    /// <summary>
    /// Writes a message followed by a new line to the console and optionally adds it to log entries.
    /// </summary>
    /// <param name="message">The message to write.</param>
    /// <param name="addToLogEntries">Whether to add the message to log entries.</param>
    public void WriteLine(string message, bool addToLogEntries = true)
    {
        if (addToLogEntries)
        {
            AddEntry(new BaseConsoleLog(message));
        }
        lock (_outputLock)
        {
            _output.WriteLine(message);
        }
    }

    /// <summary>
    /// Logs an informational message.
    /// </summary>
    /// <param name="msg">The informational message to log.</param>
    public void Info(string msg)
    {
        Write(msg);
        lock (_outputLock)
        {
            _output.WriteLine();
        }
    }

    /// <summary>
    /// Logs a warning message.
    /// </summary>
    /// <param name="msg">The warning message to log.</param>
    public void Warning(string msg)
    {
        var message = new StringBuilder().Append(CultureInfo.InvariantCulture, $"WARNING: {msg}");
        WriteLine(message.ToString(), false);
        var line = new BaseConsoleLog(msg, LogLevel.Warning);
        AddEntry(line);
    }

    /// <summary>
    /// Writes a pass message and records assertion details in the log entry.
    /// </summary>
    /// <param name="msg">The message to log.</param>
    /// <param name="passReason">The reason for passing, retained when structured assertion details are not provided.</param>
    /// <param name="isAssertion">If log is from assertion.</param>
    /// <param name="assertionDetails">Optional assertion type and expected/actual values.</param>
    /// <param name="assertionOptions">Options for controlling the output of passing assertions.</param>
    public void Pass(string? msg, string passReason, bool isAssertion, string? assertionDetails = null, AssertionOptions? assertionOptions = null)
    {
        if (isAssertion)
        {
            var options = assertionOptions ?? AssertionOptions;
            msg = LogSanitizer.Apply(DescribeAssertion(msg, assertionDetails), options, Warning)!;
            assertionDetails = LogSanitizer.Apply(assertionDetails, options, Warning);
            passReason = LogSanitizer.Apply(passReason, options, Warning)!;
            RecordAssertion(
                number => new BaseConsoleLog(msg, LogLevel.Pass, assertionDetails ?? passReason, true) { AssertionNumber = number },
                entry => BaseConsoleLog.FormatPass(entry, options.LogDetailedPassingAssertions),
                options.LogPassingAssertions);
            return;
        }

        msg ??= string.Empty;
        WriteLine($"[PASS] {msg}", false);
        AddEntry(new BaseConsoleLog(msg, LogLevel.Pass, passReason, false));
    }

    /// <summary>
    /// Logs a "Fail" message with an associated error.
    /// </summary>
    /// <param name="msg">The message to log.</param>
    /// <param name="error">The associated error.</param>
    /// <param name="isAssertion">If log is from assertion.</param>
    /// <param name="failHard">If the failure should be treated as a hard failure.</param>
    public void Fail(string? msg, ErrorMessage error, bool isAssertion, bool failHard = false)
    {
        Fail(msg, error, isAssertion, failHard, assertionDetails: null, assertionOptions: null);
    }

    /// <summary>
    /// Logs a structured assertion failure, keeping diagnostic details and the consumer message together.
    /// </summary>
    /// <param name="msg">The consumer-provided assertion message.</param>
    /// <param name="error">The associated failure reason.</param>
    /// <param name="isAssertion">If log is from assertion.</param>
    /// <param name="failHard">If the failure should be treated as a hard failure.</param>
    /// <param name="assertionDetails">Optional assertion type and expected/actual values.</param>
    /// <param name="assertionOptions">Optional options overriding the active log defaults.</param>
    public void Fail(string? msg, ErrorMessage error, bool isAssertion, bool failHard, string? assertionDetails, AssertionOptions? assertionOptions = null) =>
        Fail(msg, error, isAssertion, failHard, assertionDetails, assertionOptions, null);

    /// <summary>Records a failure whose calling line was captured earlier, for example before an asynchronous wait.</summary>
    internal void Fail(string? msg, ErrorMessage error, bool isAssertion, bool failHard, string? assertionDetails, AssertionOptions? assertionOptions, string? location)
    {
        Guard.ThrowIfNull(error);
        msg ??= string.Empty;
        var options = assertionOptions ?? AssertionOptions;
        if (isAssertion)
        {
            msg = LogSanitizer.Apply(DescribeAssertion(msg, assertionDetails), options, Warning)!;
            assertionDetails = LogSanitizer.Apply(assertionDetails, options, Warning);
            error = new ErrorMessage(LogSanitizer.Apply(error.FailureReason.TrimStart('\r', '\n'), options, Warning)!, error.StackTrace);
        }

        location = options.IncludeSourceLocation ? location ?? SourceLocator.FindCaller() : null;

        BaseConsoleLog CreateEntry(int? assertionNumber) => assertionDetails is null
            ? new BaseConsoleLog(msg, LogLevel.Fail, error, isAssertion) { AssertionNumber = assertionNumber, SourceLocation = location }
            : new BaseConsoleLog(msg, LogLevel.Fail, error, isAssertion, assertionDetails) { AssertionNumber = assertionNumber, SourceLocation = location };

        var line = isAssertion
            ? RecordAssertion(CreateEntry, BaseConsoleLog.FormatFailure)
            : CreateEntry(null);
        if (!isAssertion)
        {
            WriteLine(BaseConsoleLog.FormatFailure(line), false);
            AddEntry(line);
        }

        if (isAssertion && options.OnFailure is { } onFailure)
        {
            RunFailureHook(onFailure, line, error, assertionDetails);
        }

        if (failHard || (isAssertion && options.FailHard))
        {
            throw new SoftlyException([line]);
        }
    }

    private void RunFailureHook(Action<AssertionFailure> hook, BaseConsoleLog line, ErrorMessage error, string? details)
    {
        try
        {
            hook(new AssertionFailure(line.AssertionNumber, line.Message, error.FailureReason, details, this) { SourceLocation = line.SourceLocation });
        } catch (Exception exception)
        {
            Warning($"The OnFailure hook threw {exception.GetType().Name}: {exception.Message}");
        }
    }

    private BaseConsoleLog RecordAssertion(Func<int?, BaseConsoleLog> createEntry, Func<BaseConsoleLog, string> formatOutput, bool writeOutput = true)
    {
        BaseConsoleLog entry;
        lock (_assertionNumberLock)
        {
            entry = createEntry(++_assertionCount);
            if (writeOutput)
            {
                WriteLine($"{formatOutput(entry)}{Environment.NewLine}", false);
            }

            AddEntry(entry);
        }

        // Mirror into an active test scope so failures recorded on a custom log still fail that test at cleanup.
        var ambient = TestLogs.Current;
        if (ambient is not null && !ReferenceEquals(ambient, this))
        {
            ambient.AddEntry(entry);
        }

        return entry;
    }

    /// <summary>
    /// Logs an error message with an associated error.
    /// </summary>
    /// <param name="msg">The error message to log.</param>
    /// <param name="error">The associated error details.</param>
    /// <param name="isAssertion">If log is from assertion.</param>
    public void Error(string msg, ErrorMessage error, bool isAssertion)
    {
        Guard.ThrowIfNull(error);
        var message = new StringBuilder()
            .Append("ERROR:")
            .Append(error.FailureReason);

        if (!string.IsNullOrEmpty(error.StackTrace))
        {
            message
                .Append("Stack Trace:")
                .Append(error.StackTrace);
        }

        WriteLine(message.ToString(), false);

        var line = new BaseConsoleLog($"{msg} - {error.FailureReason}", LogLevel.Error, error, isAssertion);

        AddEntry(line);
    }

    /// <summary>
    /// Logs an error based on an <see cref="ErrorMessage"/> object.
    /// </summary>
    /// <param name="error">The <see cref="ErrorMessage"/> object to log.</param>
    public void Error(ErrorMessage error)
    {
        Guard.ThrowIfNull(error);
        var message = new StringBuilder()
            .Append("ERROR:")
            .Append(error.FailureReason);

        if (!string.IsNullOrEmpty(error.StackTrace))
        {
            message
                .Append("Stack Trace:")
                .Append(error.StackTrace);
        }

        WriteLine(message.ToString(), false);

        var line = new BaseConsoleLog(error.FailureReason, LogLevel.Error, error, false);
        AddEntry(line);
    }

    /// <summary>
    /// Logs a simple error message.
    /// </summary>
    /// <param name="msg">The error message to log.</param>
    public void Error(string msg)
    {
        var error = new ErrorMessage(msg);
        var line = new BaseConsoleLog(error.FailureReason, LogLevel.Error, error, false);
        var message = new StringBuilder()
            .Append("ERROR:")
            .Append(error.FailureReason);

        if (!string.IsNullOrEmpty(error.StackTrace))
        {
            message
                .Append("Stack Trace:")
                .Append(error.StackTrace);
        }

        WriteLine(message.ToString(), false);
        AddEntry(line);
    }

    /// <summary>
    /// Logs a known issue message.
    /// </summary>
    /// <param name="msg">The known issue message to log.</param>
    public void KnownIssue(string msg)
    {
        var line = new BaseConsoleLog(msg, LogLevel.KnownIssue);
        var message = new StringBuilder()
            .Append("KNOWN ISSUE:")
            .Append(msg)
            .ToString();

        WriteLine(message, false);
        AddEntry(line);
    }

    /// <summary>
    /// Logs a bug message.
    /// </summary>
    /// <param name="msg">The bug message to log.</param>
    public void Bug(string msg)
    {
        var line = new BaseConsoleLog(msg, LogLevel.Bug);
        var message = new StringBuilder()
            .Append("ACTIVE BUG LINKED:")
            .Append(msg)
            .ToString();

        WriteLine(message, false);
        AddEntry(line);
    }

    /// <summary>
    /// Converts all log entries to a single string with line breaks.
    /// </summary>
    /// <returns>A concatenated string of log entry messages.</returns>
    public override string ToString() => string.Join("\r\n", LogEntries.Select(entry => entry.Message).ToArray());

    /// <summary>
    /// Outputs all error messages in the log with their failure reasons.
    /// </summary>
    public void OutputErrors()
    {
        var errorNum = 1;
        var message = new StringBuilder();

        LogEntries
            .Where(errorEntry => errorEntry.LogLevel == LogLevel.Error)
            .ToList()
            .ForEach(errorEntry =>
            {
                message
                    .Clear()
                    .Append("ERROR:")
                    .Append(errorNum);

                WriteLine(message.ToString(), false);
                WriteLine(errorEntry.Error?.FailureReason ?? string.Empty, false);
                errorNum++;
            });
    }

    /// <summary>
    /// Outputs all failure messages in the log with their failure reasons.
    /// </summary>
    public void OutputFailures()
    {
        LogEntries
            .Where(failEntry => failEntry.LogLevel == LogLevel.Fail)
            .ToList()
            .ForEach(failEntry =>
            {
                WriteLine($"{BaseConsoleLog.FormatFailure(failEntry)}{Environment.NewLine}", false);
            });
    }

    private static string DescribeAssertion(string? message, string? assertionDetails)
    {
        if (!string.IsNullOrWhiteSpace(message))
        {
            return message!;
        }

        const string prefix = "Assertion:";
        var firstLine = assertionDetails?.TrimStart().Split(NewLineSeparator, 2)[0].Trim();
        return firstLine is not null && firstLine.StartsWith(prefix, StringComparison.Ordinal)
            ? firstLine.Substring(prefix.Length).Trim()
            : "Assertion";
    }
}
