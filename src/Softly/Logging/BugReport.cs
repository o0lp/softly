namespace Softly.Logging;

/// <summary>
/// Turns a failed test into a bug report that can be copied from the build output and pasted into a work item without editing.
/// The report is Markdown that also reads well as plain text. Secrets are masked in the same way as in the log.
/// </summary>
/// <remarks>The adapters fail a test with this report. Set <see cref="Enabled"/> to <see langword="false"/> for the short list of failures instead.</remarks>
public static class BugReport
{
    /// <summary>The environment variable that turns the reports off when set to <c>false</c> or <c>0</c>, and also on for <see cref="BaseLog.ThrowIfFailed()"/> when set to <c>true</c> or <c>1</c>.</summary>
    public const string EnabledVariable = "SOFTLY_BUG_REPORTS";

    /// <summary>
    /// The environment variable with a file to which every report is added, such as the job summary of GitHub Actions in <c>GITHUB_STEP_SUMMARY</c>.
    /// Each report is in a code block there, which GitHub shows with a copy button.
    /// </summary>
    public const string FileVariable = "SOFTLY_BUG_REPORT_FILE";

    /// <summary>The line above a report in a failure message.</summary>
    public const string StartMarker = "===== BUG REPORT: copy everything below this line =====";

    /// <summary>The line below a report in a failure message.</summary>
    public const string EndMarker = "===== END OF BUG REPORT =====";

    private const int MaxFailures = 20;
    private const int MaxStepsAtEachEnd = 15;
    private const int MaxBlockLength = 8000;
    private const int MaxInlineLength = 100;
    private const int MaxTitleLength = 150;
    private static readonly char[] LineBreaks = ['\r', '\n'];
    private static readonly Regex StackTraceLocation = new(" in (?<location>[^\\r\\n]+?:line [0-9]+)", RegexOptions.CultureInvariant, TimeSpan.FromSeconds(5));
    private static readonly string[] FrameworkFrames = ["at System.", "at NUnit.", "at Xunit.", "at Microsoft.VisualStudio.TestTools.", "at Microsoft.VisualStudio.TestPlatform.", "at InvokeStub_", "---"];
    private static readonly object FileLock = new();

    /// <summary>Gets or sets whether a failed test is described as a bug report. When <see langword="null"/>, the environment variable decides. On by default.</summary>
    public static bool? Enabled { get; set; }

    /// <summary>Gets or sets the file to which every report is added. When <see langword="null"/>, the environment variable decides. None by default.</summary>
    public static string? FilePath { get; set; }

    /// <summary>
    /// Adds a line about the tested system to the environment of every report, such as its address or version. Call it once before the tests run.
    /// </summary>
    /// <param name="name">What the value is, for example <c>Shop version</c>.</param>
    /// <param name="value">The value, or <see langword="null"/> to remove the line. It is masked like all other text, but do not put secrets in it.</param>
    public static void SetEnvironment(string name, string? value)
    {
        Guard.ThrowIfNullOrEmpty(name);
        BuildEnvironment.Set(name, value);
    }

    /// <summary>Gets whether failed tests are described as bug reports.</summary>
    public static bool IsEnabled => Enabled ?? !IsVariable("false", "0");

    /// <summary>Gets whether somebody asked for reports, also where the short list is the default.</summary>
    internal static bool IsRequested => Enabled ?? IsVariable("true", "1");

    /// <summary>Writes the bug report for a log, without the lines that mark its start and end.</summary>
    /// <param name="log">The log of the test.</param>
    /// <param name="info">What the test framework knows about the test.</param>
    /// <returns>The report as Markdown.</returns>
    public static string Create(BaseLog log, BugReportInfo? info = null)
    {
        Guard.ThrowIfNull(log);

        info ??= new BugReportInfo();
        var environment = BuildEnvironment.Read();
        var options = log.AssertionOptions;
        string Safe(string? text) => (LogSanitizer.Apply(text, options) ?? string.Empty).Trim();

        var failures = log.LogEntries.Where(entry => entry.LogLevel == LogLevel.Fail).Select(Failure.FromEntry).ToList();

        // FailHard and Soft blocks stop a test with the failures that are already in the log.
        var isRepeated = failures.Count > 0 && info.ErrorMessage?.Contains(SoftlyException.Heading) == true;
        if (!string.IsNullOrWhiteSpace(info.ErrorMessage) && !isRepeated)
        {
            failures.Add(new Failure("The test stopped with an error", "The test finishes without an error.", Safe(info.ErrorMessage), FirstLocation(info.ErrorStackTrace), CleanStackTrace(Safe(info.ErrorStackTrace), environment)));
        }

        var testName = Safe(info.TestName);
        var report = new StringBuilder();
        report.Append("# ").AppendLine(Title(ShortName(testName), failures)).AppendLine();
        if (testName.Length > 0)
        {
            report.Append("- **Test:** ").AppendLine(Code(testName));
        }

        report.Append("- **Failed:** ").Append(DateTimeOffset.UtcNow.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture)).AppendLine(" UTC").AppendLine();

        AppendSteps(report, log.GetSteps(), Safe(info.TestCommand));
        AppendFailures(report, failures, environment);
        foreach (var (title, content) in log.ReadReportSections())
        {
            if (content.Length > 0)
            {
                report.Append("## ").AppendLine(SingleLine(title)).AppendLine();
                AppendBlock(report, content);
            }
        }

        report.AppendLine("## Environment").AppendLine();
        foreach (var (name, value) in environment.Describe())
        {
            report.Append("- **").Append(name).Append(":** ").AppendLine(Safe(value));
        }

        var files = log.GetResultFilePaths().Where(File.Exists).Select(Path.GetFileName).ToList();
        if (files.Count > 0)
        {
            report.AppendLine().AppendLine("## Files attached to the test result").AppendLine();
            foreach (var file in files)
            {
                report.Append("- ").AppendLine(Code(Safe(file)));
            }
        }

        return report.ToString().TrimEnd();
    }

    /// <summary>Creates the report, adds it to the configured file, and puts the lines around it that show what to copy.</summary>
    internal static string Publish(BaseLog log, BugReportInfo info)
    {
        var report = Create(log, info);
        AppendToFile(log, report);
        return new StringBuilder().AppendLine(StartMarker).AppendLine().AppendLine(report).AppendLine().Append(EndMarker).ToString();
    }

    private static void AppendToFile(BaseLog log, string report)
    {
        var path = string.IsNullOrWhiteSpace(FilePath) ? Environment.GetEnvironmentVariable(FileVariable) : FilePath;
        if (string.IsNullOrWhiteSpace(path))
        {
            return;
        }

        var title = report.Split(LineBreaks, 2)[0].TrimStart('#', ' ');
        var fence = Fence(report);
        var bytes = Encoding.UTF8.GetBytes(new StringBuilder()
            .Append("### ").AppendLine(title).AppendLine()
            .Append(fence).AppendLine("markdown").AppendLine(report).AppendLine(fence).AppendLine().ToString());
        for (var attempt = 0; ; attempt++)
        {
            try
            {
                // Test projects and target frameworks run in processes of their own and share the file.
                lock (FileLock)
                {
                    using var stream = new FileStream(path, FileMode.Append, FileAccess.Write, FileShare.Read);
                    stream.Write(bytes, 0, bytes.Length);
                }

                return;
            } catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
            {
                if (attempt >= 20 || exception is not IOException or DirectoryNotFoundException)
                {
                    // A failed assertion matters more than a report that could not be written.
                    log.Warning($"The bug report could not be added to its file ({exception.GetType().Name}: {exception.Message}).");
                    return;
                }

                Thread.Sleep(25);
            }
        }
    }

    private static string Title(string test, List<Failure> failures)
    {
        if (failures.Count == 0)
        {
            return test.Length > 0 ? test : "Test report";
        }

        var first = failures[0];
        var title = first.StackTrace is null ? SingleLine(first.Summary) : first.Actual.Split(LineBreaks, 2)[0];
        if (first is { Expected: not null, StackTrace: null } && IsShort(first.Expected) && IsShort(first.Actual))
        {
            title += $" (expected {first.Expected}, but was {first.Actual})";
        }

        title = Shorten(test.Length > 0 ? $"{test}: {title}" : title, MaxTitleLength);
        return failures.Count == 1 ? title : string.Format(CultureInfo.InvariantCulture, "{0} and {1} more", title, failures.Count - 1);

        static bool IsShort(string value) => value.Length is > 0 and <= 40 && value.IndexOfAny(LineBreaks) < 0;
    }

    // "Shop.Tests.CheckoutTests.AddsTax(10)" becomes "CheckoutTests.AddsTax(10)". Arguments can contain dots too.
    private static string ShortName(string testName)
    {
        var arguments = testName.IndexOf('(');
        var name = arguments < 0 ? testName : testName.Substring(0, arguments);
        var method = name.LastIndexOf('.');
        var type = method <= 0 ? -1 : name.LastIndexOf('.', method - 1);
        return testName.Substring(type + 1);
    }

    private static string? FirstLocation(string? stackTrace)
    {
        if (stackTrace is null)
        {
            return null;
        }

        var match = StackTraceLocation.Match(stackTrace);
        return match.Success ? match.Groups["location"].Value : null;
    }

    // The calls of the test framework below the test say nothing about the bug, and full paths can contain the name of a person.
    private static string CleanStackTrace(string stackTrace, BuildEnvironment environment)
    {
        var lines = stackTrace.Split(LineBreaks, StringSplitOptions.RemoveEmptyEntries).Select(line => line.Trim()).ToList();
        var last = lines.FindLastIndex(line => !FrameworkFrames.Any(frame => line.StartsWith(frame, StringComparison.Ordinal)));
        return string.Join("\n", lines.Take(last < 0 ? lines.Count : last + 1)
            .Select(line => StackTraceLocation.Replace(line, match => $" in {environment.ShortenLocation(match.Groups["location"].Value)}")));
    }

    private static void AppendSteps(StringBuilder report, IReadOnlyList<string> steps, string testCommand)
    {
        var lines = Combine(steps);
        if (testCommand.Length > 0)
        {
            lines.Add($"{(lines.Count == 0 ? "Run the automated test" : "To do all of this automatically, run the test")}: {Code(testCommand)}");
        }

        if (lines.Count == 0)
        {
            return;
        }

        report.AppendLine("## Steps to reproduce").AppendLine();
        for (var index = 0; index < lines.Count; index++)
        {
            if (index == MaxStepsAtEachEnd && lines.Count > 2 * MaxStepsAtEachEnd + 1)
            {
                var skipped = lines.Count - 2 * MaxStepsAtEachEnd;
                report.Append(index + 1).Append(". (").Append(skipped).AppendLine(" more steps, which are in the log of the test)");
                index += skipped - 1;
                continue;
            }

            report.Append(index + 1).Append(". ").AppendLine(lines[index]);
        }

        report.AppendLine();
    }

    // A test that polls would otherwise fill the report with the same step.
    private static List<string> Combine(IReadOnlyList<string> steps)
    {
        var lines = new List<string>();
        for (var index = 0; index < steps.Count;)
        {
            var end = index + 1;
            while (end < steps.Count && steps[end] == steps[index])
            {
                end++;
            }

            lines.Add(end - index == 1 ? steps[index] : string.Format(CultureInfo.InvariantCulture, "{0} ({1} times in a row)", steps[index], end - index));
            index = end;
        }

        return lines;
    }

    private static void AppendFailures(StringBuilder report, List<Failure> failures, BuildEnvironment environment)
    {
        if (failures.Count == 1)
        {
            var failure = failures[0];
            if (failure.Expected is not null)
            {
                report.AppendLine("## Expected result").AppendLine();
                AppendValue(report, failure.StackTrace is null ? failure.Summary : null, failure.Expected);
            }

            report.AppendLine("## Actual result").AppendLine();
            AppendValue(report, failure.StackTrace is null ? failure.Summary : null, failure.Actual);
            AppendWhere(report, failure, environment);
            return;
        }

        for (var index = 0; index < failures.Count && index < MaxFailures; index++)
        {
            var failure = failures[index];
            report.Append("## Failure ").Append(index + 1).Append(" of ").Append(failures.Count).Append(": ").AppendLine(Shorten(SingleLine(failure.Summary), MaxTitleLength)).AppendLine();
            if (failure.Expected is not null)
            {
                AppendValue(report, "**Expected:**", failure.Expected);
            }

            AppendValue(report, "**Actual:**", failure.Actual);
            AppendWhere(report, failure, environment);
        }

        if (failures.Count > MaxFailures)
        {
            report.Append(failures.Count - MaxFailures).AppendLine(" more failures are in the log of the test.").AppendLine();
        }
    }

    private static void AppendWhere(StringBuilder report, Failure failure, BuildEnvironment environment)
    {
        if (failure.Location is not null)
        {
            report.Append(failure.StackTrace is null ? "Checked at " : "Thrown at ").Append(environment.DescribeLocation(failure.Location)).AppendLine(".").AppendLine();
        }

        if (!string.IsNullOrEmpty(failure.StackTrace))
        {
            AppendBlock(report, failure.StackTrace!);
        }
    }

    private static void AppendValue(StringBuilder report, string? label, string value)
    {
        label = label is null ? null : SingleLine(label);
        label = label is null || label.EndsWith(":**", StringComparison.Ordinal) ? label : $"{label}:";
        if (value.Length <= MaxInlineLength && value.IndexOfAny(LineBreaks) < 0)
        {
            report.Append(label is null ? string.Empty : $"{label} ").AppendLine(label is null ? value : Code(value)).AppendLine();
            return;
        }

        if (label is not null)
        {
            report.AppendLine(label).AppendLine();
        }

        AppendBlock(report, value);
    }

    private static void AppendBlock(StringBuilder report, string content)
    {
        content = content.Length > MaxBlockLength
            ? string.Format(CultureInfo.InvariantCulture, "{0}\n... ({1} more characters)", content.Substring(0, MaxBlockLength), content.Length - MaxBlockLength)
            : content;
        var fence = Fence(content);
        report.Append(fence).AppendLine("text").AppendLine(content).AppendLine(fence).AppendLine();
    }

    // A fence has to be longer than any row of backticks in its content.
    private static string Fence(string content) => new('`', Math.Max(3, LongestRunOfBackticks(content) + 1));

    internal static string Code(string value)
    {
        if (value.Length == 0)
        {
            return "(empty)";
        }

        var run = LongestRunOfBackticks(value);
        var quotes = new string('`', run + 1);
        return run == 0 ? $"{quotes}{value}{quotes}" : $"{quotes} {value} {quotes}";
    }

    private static int LongestRunOfBackticks(string text)
    {
        var longest = 0;
        var current = 0;
        foreach (var character in text)
        {
            current = character == '`' ? current + 1 : 0;
            longest = Math.Max(longest, current);
        }

        return longest;
    }

    private static string SingleLine(string text) => string.Join(" ", text.Split(LineBreaks, StringSplitOptions.RemoveEmptyEntries)).Trim();

    private static string Shorten(string text, int length) => text.Length > length ? $"{text.Substring(0, length).TrimEnd()}..." : text;

    private static bool IsVariable(string word, string digit)
    {
        var value = Environment.GetEnvironmentVariable(EnabledVariable);
        return string.Equals(value, word, StringComparison.OrdinalIgnoreCase) || value == digit;
    }

    private sealed record Failure(string Summary, string? Expected, string Actual, string? Location, string? StackTrace)
    {
        private const string ExpectedLabel = "Expected:";
        private const string ActualLabel = "Actual:";

        public static Failure FromEntry(BaseConsoleLog entry)
        {
            var (expected, actual) = Split(entry.AdditionalInfo);
            var reason = (entry.Error?.FailureReason ?? string.Empty).Trim();
            var summary = entry.Message.Trim();
            return new Failure(
                summary.Length > 0 ? summary : "Test failed",
                expected,
                actual ?? (reason.Length > 0 ? reason : entry.AdditionalInfo.Trim()),
                entry.SourceLocation,
                null);
        }

        // Assertions record "Expected:" and "Actual:" lines, and either value can continue on more lines.
        private static (string? Expected, string? Actual) Split(string details)
        {
            var expected = FindLabel(details, ExpectedLabel, 0);
            var actual = expected < 0 ? -1 : FindLabel(details, ActualLabel, expected);
            return actual < 0
                ? (null, null)
                : (details.Substring(expected + ExpectedLabel.Length, actual - expected - ExpectedLabel.Length).Trim(), details.Substring(actual + ActualLabel.Length).Trim());
        }

        private static int FindLabel(string details, string label, int start)
        {
            for (var index = start; (index = details.IndexOf(label, index, StringComparison.Ordinal)) >= 0; index++)
            {
                if (index == 0 || details[index - 1] == '\n')
                {
                    return index;
                }
            }

            return -1;
        }
    }
}
