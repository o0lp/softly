using Softly.Exceptions;
using Softly.Logging;
using System.Reflection;
using System.Text;
using Xunit.Abstractions;

namespace Softly.XUnit;

/// <summary>
/// Provides opt-in per-test Softly logging for xUnit. Inherit from this class; assertion failures are raised when the
/// test class instance is disposed, which fails the test.
/// </summary>
public abstract class SoftlyXUnitTest : IDisposable
{
    private readonly ITestOutputHelper _output;
    private readonly OutputWriter _writer;
    private readonly TestLogScope _scope;
    private bool _disposed;

    /// <summary>Starts an isolated assertion log that writes to the xUnit test output.</summary>
    /// <param name="output">The xUnit output helper injected into the test class.</param>
    /// <param name="assertionOptions">Optional pass-output defaults for this test.</param>
    protected SoftlyXUnitTest(ITestOutputHelper output, AssertionOptions? assertionOptions = null)
    {
#if NET6_0_OR_GREATER
        ArgumentNullException.ThrowIfNull(output);
#else
        if (output is null)
        {
            throw new ArgumentNullException(nameof(output));
        }
#endif
        _output = output;
        _writer = new OutputWriter(output);
        _scope = TestLogs.BeginScope(_writer, assertionOptions);
    }

    /// <summary>Gets the log shared by ambient extensions and explicit Verify calls.</summary>
    protected BaseLog Logging => _scope.Log;

    /// <summary>Gets or sets an optional test name used when writing log files. Defaults to the test class name.</summary>
    protected string? TestName { get; set; }

    /// <summary>Fails the current test if assertions failed, writes the log file when enabled, then restores the previous log.</summary>
    public void Dispose()
    {
        Dispose(true);
        GC.SuppressFinalize(this);
    }

    /// <summary>Releases the Softly log, raising a <see cref="SoftlyException"/> when any assertion failed.</summary>
    /// <param name="disposing">True when called from <see cref="Dispose()"/>.</param>
    protected virtual void Dispose(bool disposing)
    {
        if (_disposed || !disposing)
        {
            return;
        }

        _disposed = true;
        try
        {
            try
            {
                var path = SoftlyLogFiles.WriteIfEnabled(_scope.Log, TestName ?? GetType().Name);
                if (path is not null)
                {
                    _output.WriteLine($"Softly log file: {path}");
                }
            } catch (Exception exception) when (_scope.Log.FailCount > 0)
            {
                // Assertion failures matter more than a report that could not be written.
                _scope.Log.Warning($"The Softly log file could not be written ({exception.GetType().Name}: {exception.Message}).");
            }

            _writer.Flush();
            _scope.Log.ThrowIfFailed(Describe());
        } finally
        {
            _scope.Dispose();
        }
    }

    // xUnit v2 does not tell a test its own name. Its output helper knows it in a private field, and without that the class is named.
    private BugReportInfo Describe()
    {
        ITest? test = null;
        try
        {
            test = _output.GetType().GetField("test", BindingFlags.Instance | BindingFlags.NonPublic)?.GetValue(_output) as ITest;
        } catch (Exception)
        {
            // The report is still useful without the name of the method.
        }

        var type = GetType().FullName;
        var method = test?.TestCase?.TestMethod?.Method?.Name;
        return new BugReportInfo
        {
            TestName = TestName ?? test?.DisplayName ?? type,
            TestCommand = $"dotnet test --filter \"{(method is null ? $"FullyQualifiedName~{type}" : $"FullyQualifiedName={type}.{method}")}\""
        };
    }

    private sealed class OutputWriter(ITestOutputHelper output) : TextWriter
    {
        public override Encoding Encoding => Encoding.UTF8;

        // The xUnit v2 output helper only writes whole lines, so partial writes wait for the end of the line.
        private readonly StringBuilder _pending = new();

        public override void Write(char value) => _pending.Append(value);

        public override void Write(string? value) => _pending.Append(value);

        public override void WriteLine() => WriteLine(string.Empty);

        public override void WriteLine(string? value)
        {
            var line = _pending.Append(value).ToString();
            _pending.Clear();
            output.WriteLine(line);
        }

        public override void Flush()
        {
            if (_pending.Length > 0)
            {
                WriteLine(string.Empty);
            }
        }
    }
}
