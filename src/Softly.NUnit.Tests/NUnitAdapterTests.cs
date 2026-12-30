using Softly.Exceptions;
using Softly.Logging;

namespace Softly.NUnit.Tests;

public sealed class NUnitAdapterTests : SoftlyNUnitTest
{
    [Test]
    public void AmbientExtensionsRecordToTheTestLog()
    {
        const int status = 200;

        status.IsEqualTo(200);
        "ready".IsEqualTo("ready");

        Assert.That(Logging.PassCount, Is.EqualTo(2));
        Assert.That(Logging.AssertionFailCount, Is.EqualTo(0));
    }
}

public sealed class NUnitLifecycleTests
{
    private static global::NUnit.Framework.Internal.TestResult CurrentResult => global::NUnit.Framework.Internal.TestExecutionContext.CurrentContext.CurrentResult;

    [Test]
    public void AssertionsKeepRunningAfterAFailureAndCleanupFailsTheTest()
    {
        var log = SoftlyNUnitLifecycle.Initialize();
        try
        {
            "a".IsEqualTo("b", "first");
            "c".IsEqualTo("d", "second");
            Assert.That(log.AssertionFailCount, Is.EqualTo(2));
        } finally
        {
            var exception = Assert.Throws<AssertionException>(SoftlyNUnitLifecycle.Cleanup);
            Assert.That(exception!.Message, Does.Contain("first").And.Contain("second"));
        }
    }

    [Test]
    public void CleanupKeepsTheFailureOfTheTestBody()
    {
        Exception? thrown = null;
        using (new global::NUnit.Framework.Internal.TestExecutionContext.IsolatedContext())
        {
            SoftlyNUnitLifecycle.Initialize();
            "a".IsEqualTo("b", "soft failure");
            CurrentResult.RecordException(new InvalidOperationException("hard failure"));
            // Assert.Catch would run the cleanup with a result of its own, which has not failed.
            try
            {
                SoftlyNUnitLifecycle.Cleanup();
            } catch (Exception exception)
            {
                thrown = exception;
                CurrentResult.RecordTearDownException(exception);
            }

            Assert.That(CurrentResult.Message, Does.Contain("hard failure").And.Contain("soft failure"));
        }

        // NUnit 5 drops the earlier failure when teardown throws an AssertionException.
        Assert.That(thrown, Is.TypeOf<SoftlyException>());
    }

    [TestCase(1)]
    public void TheBugReportNamesTheTest(int row)
    {
        SoftlyNUnitLifecycle.Initialize();
        row.IsEqualTo(2, "row");

        var message = Assert.Throws<AssertionException>(SoftlyNUnitLifecycle.Cleanup)!.Message;

        Assert.That(message, Does.Contain("# NUnitLifecycleTests.TheBugReportNamesTheTest(1): row (expected 2, but was 1)"));
        Assert.That(message, Does.Contain("dotnet test --filter \"FullyQualifiedName~Softly.NUnit.Tests.NUnitLifecycleTests.TheBugReportNamesTheTest\""));
    }

    [Test]
    public void AnExceptionInTheTestBodyIsReportedInTheOutput()
    {
        using (new global::NUnit.Framework.Internal.TestExecutionContext.IsolatedContext())
        {
            var log = SoftlyNUnitLifecycle.Initialize();
            log.Step("Open the cart");
            CurrentResult.RecordException(new InvalidOperationException("no cart"));

            SoftlyNUnitLifecycle.Cleanup();

            Assert.That(CurrentResult.Output, Does.Contain(BugReport.StartMarker).And.Contain("1. Open the cart").And.Contain("InvalidOperationException : no cart"));
        }
    }

    [Test]
    public void InitializingTwiceIsRejectedAndCleanupWithoutInitializeIsIgnored()
    {
        SoftlyNUnitLifecycle.Initialize();
        try
        {
            Assert.Throws<InvalidOperationException>(() => SoftlyNUnitLifecycle.Initialize());
        } finally
        {
            SoftlyNUnitLifecycle.Cleanup();
        }

        Assert.DoesNotThrow(SoftlyNUnitLifecycle.Cleanup);
    }

    [Test]
    [NonParallelizable]
    public void LogFileIsAttachedWhenEnabled()
    {
        var directory = Path.Combine(Path.GetTempPath(), $"Softly-{Guid.NewGuid():N}");
        var previousDirectory = SoftlyLogFiles.Directory;
        SoftlyLogFiles.Directory = directory;
        SoftlyLogFiles.Enabled = true;
        try
        {
            SoftlyNUnitLifecycle.Initialize();
            "x".IsEqualTo("x", "file content");
            SoftlyNUnitLifecycle.Cleanup();

            var file = Directory.GetFiles(directory, "*.txt").Single();
            Assert.That(File.ReadAllText(file), Does.Contain("file content"));
        } finally
        {
            SoftlyLogFiles.Enabled = null;
            SoftlyLogFiles.Directory = previousDirectory;
            if (Directory.Exists(directory))
            {
                Directory.Delete(directory, true);
            }
        }
    }

    [Test]
    public void PartialWritesReachTheTestOutput()
    {
        var log = SoftlyNUnitLifecycle.Initialize();
        try
        {
            log.Info("informational line");
            log.Write("partial");
        } finally
        {
            SoftlyNUnitLifecycle.Cleanup();
        }

        Assert.That(CurrentResult.Output, Does.Contain("informational line").And.Contain("partial"));
    }

    [Test]
    public void CleanupRecordsAFailureOnlyOnce()
    {
        var log = SoftlyNUnitLifecycle.Initialize();
        "a".IsEqualTo("b", "reported once");

        // Assert.Throws runs its delegate against a separate result, which would hide a duplicate.
        try
        {
            SoftlyNUnitLifecycle.Cleanup();
        } catch (AssertionException)
        {
            Assert.That(log.AssertionFailCount, Is.EqualTo(1));
            Assert.That(CurrentResult.AssertionResults, Is.Empty);
            return;
        }

        Assert.Fail("Cleanup should fail the test.");
    }

    [Test]
    public void RegisteredEvidenceIsAttachedAndMissingFilesAreIgnored()
    {
        var file = Path.GetTempFileName();
        var log = SoftlyNUnitLifecycle.Initialize();
        log.AddResultFilePath(file);
        log.AddResultFilePath(file + ".missing");

        SoftlyNUnitLifecycle.Cleanup();

        Assert.That(CurrentResult.TestAttachments.Select(attachment => attachment.FilePath), Is.EqualTo(new[] { file }));
    }

    [Test]
    [NonParallelizable]
    public void AnUnwritableReportDoesNotHideAssertionFailures()
    {
        // A file where the directory should be makes the report impossible to write.
        var blocker = Path.GetTempFileName();
        var previousDirectory = SoftlyLogFiles.Directory;
        SoftlyLogFiles.Directory = blocker;
        SoftlyLogFiles.Enabled = true;
        try
        {
            SoftlyNUnitLifecycle.Initialize();
            "a".IsEqualTo("b", "real failure");

            var exception = Assert.Throws<AssertionException>(SoftlyNUnitLifecycle.Cleanup);
            Assert.That(exception!.Message, Does.Contain("real failure"));
        } finally
        {
            SoftlyLogFiles.Enabled = null;
            SoftlyLogFiles.Directory = previousDirectory;
            File.Delete(blocker);
        }
    }
}
