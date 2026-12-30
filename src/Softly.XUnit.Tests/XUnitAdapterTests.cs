using Softly.Exceptions;
using Softly.Logging;
using Xunit.Abstractions;

namespace Softly.XUnit.Tests;

public sealed class XUnitAdapterTests : SoftlyXUnitTest
{
    private readonly ITestOutputHelper _output;

    public XUnitAdapterTests(ITestOutputHelper output) : base(output) => _output = output;

    [Fact]
    public void AmbientExtensionsRecordToTheTestLog()
    {
        "ready".IsEqualTo("ready");

        Assert.Equal(1, Logging.PassCount);
    }

    [Fact]
    public async Task AmbientLogFlowsAcrossAwaits()
    {
        await Task.Delay(1);
        "ready".IsEqualTo("ready");

        Assert.Equal(1, Logging.PassCount);
    }

    [Fact]
    public void DisposeThrowsWhenAssertionsFailedAndRestoresThePreviousLog()
    {
        var outer = TestLogs.Log;
        var inner = new FailingTest(_output);
        inner.RecordFailures();

        var exception = Assert.Throws<SoftlyException>(inner.Dispose);

        Assert.Contains("inner failure", exception.Message);
        Assert.Contains("- **Test:** `Softly.XUnit.Tests.XUnitAdapterTests.DisposeThrowsWhenAssertionsFailedAndRestoresThePreviousLog`", exception.Message);
        Assert.Contains("DisposeThrowsWhenAssertionsFailedAndRestoresThePreviousLog\"", exception.Message);
        Assert.Same(outer, TestLogs.Log);
        inner.Dispose();
    }

    [Fact]
    public void PartialWritesAreJoinedIntoLinesAndFlushedOnDispose()
    {
        var output = new RecordingOutput();
        var test = new WritingTest(output);
        test.WriteEntries();
        test.Dispose();

        Assert.Equal(["informational line", "partial line", "unfinished"], output.Lines);
    }

    private sealed class WritingTest(ITestOutputHelper output) : SoftlyXUnitTest(output)
    {
        public void WriteEntries()
        {
            Logging.Info("informational line");
            Logging.Write("partial ");
            Logging.WriteLine("line");
            Logging.Write("unfinished");
        }
    }

    private sealed class RecordingOutput : ITestOutputHelper
    {
        public List<string> Lines { get; } = [];

        public void WriteLine(string message) => Lines.Add(message);

        public void WriteLine(string format, params object[] args) => Lines.Add(string.Format(System.Globalization.CultureInfo.InvariantCulture, format, args));
    }

    private sealed class FailingTest(ITestOutputHelper output) : SoftlyXUnitTest(output)
    {
        public void RecordFailures() => "a".IsEqualTo("b", "inner failure");
    }
}
