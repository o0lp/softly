using Softly;
using Softly.Exceptions;
using Softly.Logging;
using Softly.MSTest;
using Softly.NUnit;
using System.Runtime.InteropServices;

var adapters = new[]
{
    typeof(Softly.MSTest.SoftlyMSTestTest),
    typeof(Softly.NUnit.SoftlyNUnitTest),
    typeof(Softly.XUnit.SoftlyXUnitTest),
    typeof(Softly.XUnit.V3.SoftlyXUnitTest),
};

if (adapters.Any(type => !type.IsAbstract))
{
    throw new InvalidOperationException("The installed adapter base classes must be available.");
}

var jsonLog = new BaseLog(output: TextWriter.Null);
Assertions.Verify((object)new { Name = "ready" }, jsonLog)
    .IsEquivalentTo(new { Name = "ready" }, "JSON comparison");
jsonLog.ThrowIfFailed();

var log = new BaseLog(output: TextWriter.Null);
Assertions.Verify("https://example.test/?password=secret", log).Equals("two", "first failure");
Assertions.Verify("three", log).Equals("four", "second failure");
if (log.AssertionFailCount != 2)
{
    throw new InvalidOperationException("The installed package did not accumulate both failures.");
}

try
{
    log.ThrowIfFailed();
    throw new InvalidOperationException("The installed package did not fail during finalization.");
} catch (SoftlyException exception)
{
    if (!exception.Message.Contains("first failure") || !exception.Message.Contains("second failure"))
    {
        throw new InvalidOperationException("The installed package lost failure details.", exception);
    }

    if (exception.Message.Contains("secret"))
    {
        throw new InvalidOperationException("The installed package exposed a redacted value.", exception);
    }
}

try
{
    log.AssertAll();
    throw new InvalidOperationException("The installed MSTest adapter did not fail during finalization.");
} catch (Microsoft.VisualStudio.TestTools.UnitTesting.AssertFailedException exception)
{
    if (!exception.Message.Contains("first failure") || !exception.Message.Contains("second failure"))
    {
        throw new InvalidOperationException("The installed MSTest adapter lost failure details.", exception);
    }
}

var nunitLog = SoftlyNUnitLifecycle.Initialize();
Assertions.Verify("one", nunitLog).Equals("two", "NUnit failure");
try
{
    SoftlyNUnitLifecycle.Cleanup();
    throw new InvalidOperationException("The installed NUnit adapter did not fail during cleanup.");
} catch (NUnit.Framework.AssertionException exception)
{
    if (!exception.Message.Contains("NUnit failure"))
    {
        throw new InvalidOperationException("The installed NUnit adapter lost failure details.", exception);
    }
}

var xunit2 = new Xunit2Fixture(new OutputHelper());
Assertions.Verify("one").Equals("two", "xUnit v2 failure");
ExpectSoftlyFailure(xunit2.Dispose, "xUnit v2 failure");

var xunit3 = new Xunit3Fixture(new OutputHelper());
Assertions.Verify("one").Equals("two", "xUnit v3 failure");
ExpectSoftlyFailure(xunit3.Dispose, "xUnit v3 failure");

Console.WriteLine($"Installed Softly packages loaded and aggregated failures on {RuntimeInformation.FrameworkDescription}.");

static void ExpectSoftlyFailure(Action dispose, string expectedMessage)
{
    try
    {
        dispose();
        throw new InvalidOperationException("The installed xUnit adapter did not fail during disposal.");
    } catch (SoftlyException exception)
    {
        if (!exception.Message.Contains(expectedMessage))
        {
            throw new InvalidOperationException("The installed xUnit adapter lost failure details.", exception);
        }
    }
}

internal sealed class Xunit2Fixture(Xunit.Abstractions.ITestOutputHelper output) : Softly.XUnit.SoftlyXUnitTest(output);

internal sealed class Xunit3Fixture(Xunit.ITestOutputHelper output) : Softly.XUnit.V3.SoftlyXUnitTest(output);

internal sealed class OutputHelper : Xunit.Abstractions.ITestOutputHelper, Xunit.ITestOutputHelper
{
    public string Output => string.Empty;

    public void Write(string message) { }

    public void Write(string format, params object[] args) { }

    public void WriteLine(string message) { }

    public void WriteLine(string format, params object[] args) { }
}
