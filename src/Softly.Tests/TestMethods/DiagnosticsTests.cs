using System.Globalization;
using System.Runtime.CompilerServices;

namespace Softly.Tests.TestMethods;

[TestClass]
[TestCategory(TestTrait.Unit, TestTrait.Logging)]
public sealed class DiagnosticsTests
{
    private static string Output(Action run, AssertionOptions? options = null)
    {
        var writer = new StringWriter();
        using var scope = TestLogs.BeginScope(writer, options);
        run();
        return writer.ToString();
    }

    private static int Line([CallerLineNumber] int line = 0) => line;

    [TestMethod]
    public void FailuresShowTheTestSourceLine()
    {
        using var scope = TestLogs.BeginScope();

        var first = Line() + 1;
        1.IsEqualTo(2);
        Assertions.Verify("a").Equals("b");
        1.IsEqualTo(1);

        var entries = scope.Log.LogEntries;
        Assert.EndsWith($"DiagnosticsTests.cs:line {first}", entries[0].SourceLocation!);
        Assert.EndsWith($"DiagnosticsTests.cs:line {first + 1}", entries[1].SourceLocation!);
        Assert.IsNull(entries[2].SourceLocation);
        Assert.Contains($"Location: {entries[0].SourceLocation}", Assert.ThrowsExactly<SoftlyException>(scope.Log.ThrowIfFailed).Message);
    }

    [TestMethod]
    public async Task AsynchronousFailuresShowTheTestSourceLine()
    {
        using var scope = TestLogs.BeginScope();
        using var response = new HttpResponseMessage { Content = new StringContent("body") };

        var first = Line() + 1;
        await Assertions.EventuallyAsync(NeverReadyAsync, TimeSpan.FromMilliseconds(5), "eventually", TimeSpan.FromMilliseconds(1));
        await Assertions.ThrowsAsync<InvalidOperationException>(async () => await Task.Delay(1), "throws");
        await Assertions.DoesNotThrowAsync(ThrowLaterAsync, "does not throw");
        await response.ContentContainsAsync("missing");

        var entries = scope.Log.LogEntries;
        Assert.HasCount(4, entries);
        for (var index = 0; index < entries.Count; index++)
        {
            Assert.EndsWith($"DiagnosticsTests.cs:line {first + index}", entries[index].SourceLocation!);
        }
    }

    private static async Task<bool> NeverReadyAsync()
    {
        await Task.Yield();
        return false;
    }

    private static async Task ThrowLaterAsync()
    {
        await Task.Delay(1);
        throw new InvalidOperationException();
    }

    [TestMethod]
    public void SourceLocationCanBeTurnedOffAndReachesTheFailureHook()
    {
        string? hooked = null;
        var with = Output(() => 1.IsEqualTo(2), new AssertionOptions { OnFailure = failure => hooked = failure.SourceLocation });
        var without = Output(() => 1.IsEqualTo(2), new AssertionOptions { IncludeSourceLocation = false });

        Assert.Contains("DiagnosticsTests.cs", hooked!);
        Assert.Contains("Location: ", with);
        Assert.DoesNotContain("Location: ", without);
    }

    [TestMethod]
    public void SourceLocationSkipsHelpersHiddenFromStackTraces()
    {
        using var scope = TestLogs.BeginScope();

        var line = Line() + 1;
        HiddenHelper();

        Assert.EndsWith($"DiagnosticsTests.cs:line {line}", scope.Log.LogEntries[0].SourceLocation!);
    }

    [System.Diagnostics.StackTraceHidden]
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void HiddenHelper() => 1.IsEqualTo(2);

    [TestMethod]
    public void UnexpectedExceptionsInASoftBlockAreRedactedAndLocated()
    {
        using var scope = TestLogs.BeginScope();

        var exception = Assert.ThrowsExactly<SoftlyException>(() =>
            Assertions.Soft(() => throw new InvalidOperationException("GET https://x/?token=hunter2 failed"), "step"));

        Assert.DoesNotContain("hunter2", exception.Message);
        Assert.Contains("DiagnosticsTests.cs:line", exception.Message);
    }

    [TestMethod]
    public void DatesThatDifferByLessThanASecondLookDifferent()
    {
        var date = new DateTime(2026, 1, 2, 3, 4, 5, DateTimeKind.Utc);
        var output = Output(() =>
        {
            date.AddMilliseconds(1).IsEqualTo(date);
            new DateTimeOffset(date).AddTicks(1).IsEqualTo(new DateTimeOffset(date));
            new[] { date.AddMilliseconds(2) }.SequenceEquals([date]);
        });

        Assert.Contains("Expected: 2026-01-02 03:04:05Z", output);
        Assert.Contains("Actual: 2026-01-02 03:04:05.001Z", output);
        Assert.Contains("Actual: 2026-01-02 03:04:05.0000001+00:00", output);
        Assert.Contains("03:04:05.002Z", output);
    }

    [TestMethod]
    public void NumberTextIsTheSameInEveryCulture()
    {
        var previous = CultureInfo.CurrentCulture;
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("de-DE");
        try
        {
            using var scope = TestLogs.BeginScope();
            1.5.IsGreaterThan(2.5);
            1.5.IsInRange(2.5, 3.5);
            1.5.IsCloseTo(3.5, 0.5);

            foreach (var entry in scope.Log.LogEntries)
            {
                Assert.DoesNotContain(",5", entry.AdditionalInfo);
                Assert.DoesNotContain(",5", entry.Error!.FailureReason);
            }
        } finally
        {
            CultureInfo.CurrentCulture = previous;
        }
    }

    [TestMethod]
    public void SequenceFailuresListTheDifferences()
    {
        var output = Output(() =>
        {
            new[] { new { Id = 1 }, new { Id = 2 } }.SequenceEquals([new { Id = 1 }, new { Id = 3 }, new { Id = 4 }]);
            new[] { 1, 2, 2 }.HasSameItemsAs([1, 2, 3]);
            new[] { 1, 2 }.SequenceEquals([1]);
            Enumerable.Range(0, 50).SequenceEquals(Enumerable.Range(1, 50));
            new[] { new string('x', 3) }.Select(text => new { Text = new string('y', 600) + text }).SequenceEquals([]);
        });

        Assert.Contains("[1]: expected {\"Id\":3}, actual {\"Id\":2}", output);
        Assert.Contains("[2]: expected {\"Id\":4}, actual <missing>", output);
        Assert.Contains("missing 3", output);
        Assert.Contains("unexpected 2", output);
        Assert.Contains("[1]: expected <missing>, actual 2", output);
        Assert.Contains("... more differences not shown", output);
        Assert.DoesNotContain("[10]: expected", output);
        Assert.Contains("(too large to show)", output);
    }

    [TestMethod]
    public void SequencesAreEnumeratedOncePerAssertion()
    {
        var enumerations = 0;
        IEnumerable<int> Values()
        {
            enumerations++;
            yield return 1;
            yield return 2;
        }

        using var scope = TestLogs.BeginScope();
        Values().IsNotEmpty();
        Values().ContainsValue(1);
        Values().DoesNotContainValue(3);
        Values().IsInOrder();
        Values().HasCount(2);

        Assert.AreEqual(5, enumerations);
        Assert.AreEqual(0, scope.Log.FailCount);
    }

    [TestMethod]
    public void ProblemsInTheActualValueAreRecordedInsteadOfThrown()
    {
        using var scope = TestLogs.BeginScope();

        Assertions.Verify((List<string>)null!).Equals(["a"], "null list", sortLists: true);
        Assertions.Verify((List<List<string>>)null!).Equals([["a"]], "null nested list");
        new string('a', 40).Matches("^(a+)+b$");
        new string('a', 40).DoesNotMatch("^(a+)+b$");

        Assert.AreEqual(4, scope.Log.AssertionFailCount);
        Assert.Contains("timed out", scope.Log.LogEntries[2].Error!.FailureReason);
        Assert.Contains("timed out", scope.Log.LogEntries[3].Error!.FailureReason);
    }

    [TestMethod]
    [DataRow("{\"accessToken\":\"LEAK\"}")]
    [DataRow("{\"clientSecret\": \"LEAK\", \"id_token\":\"LEAK\"}")]
    [DataRow("{\"Authorization\":\"Basic LEAK\"}")]
    [DataRow("{\"body\":\"{\\\"password\\\":\\\"LEAK\\\"}\"}")]
    [DataRow("Authorization: Basic LEAK==")]
    [DataRow("sent Bearer LEAKabc.123.xyz")]
    [DataRow("Server=db; Password=LEAK;")]
    [DataRow("password=LEAK&user=a")]
    public void CommonSecretFormatsAreMasked(string text)
    {
        var output = Output(() => Assertions.Verify(text).Equals("other", "secret"));

        Assert.DoesNotContain("LEAK", output);
        Assert.Contains("***", output);
    }

    [TestMethod]
    public void NumericSecretsAreMaskedAndProseIsNot()
    {
        var output = Output(() => Assertions.Verify("{\"pw\": 1234} uses bearer authentication, tokens: 5").Equals("other", "text"));

        Assert.DoesNotContain("1234", output);
        Assert.Contains("uses bearer authentication, tokens: 5", output);
    }

    [TestMethod]
    [DoNotParallelize]
    public async Task RequireScopeRejectsAssertionsThatNothingWouldCheck()
    {
        // A flow without an inherited log, like a test that forgot the adapter base class.
        Task task;
        using (ExecutionContext.SuppressFlow())
        {
            task = Task.Run(() =>
            {
                TestLogs.RequireScope = true;
                try
                {
                    var exception = Assert.ThrowsExactly<InvalidOperationException>(() => 1.IsEqualTo(1));
                    Assert.Contains("BeginScope", exception.Message);
                    using var scope = TestLogs.BeginScope();
                    1.IsEqualTo(1);
                    Assert.AreEqual(1, scope.Log.PassCount);
                } finally
                {
                    TestLogs.RequireScope = false;
                }
            });
        }

        await task;
    }

    [TestMethod]
    public void JsonFormatterWritesMachineReadableResults()
    {
        using var scope = TestLogs.BeginScope();
        1.IsEqualTo(1, "same");
        1.IsEqualTo(2, "different");
        scope.Log.Info("note");

        var formatter = new JsonLogFormatter();
        using var document = System.Text.Json.JsonDocument.Parse(formatter.Format(scope.Log, "Sample"));
        var root = document.RootElement;

        Assert.AreEqual(".json", formatter.FileExtension);
        Assert.AreEqual("Sample", root.GetProperty("testName").GetString());
        Assert.AreEqual("failed", root.GetProperty("result").GetString());
        Assert.AreEqual(1, root.GetProperty("passed").GetInt32());
        Assert.AreEqual(1, root.GetProperty("failed").GetInt32());
        var failure = root.GetProperty("entries")[1];
        Assert.AreEqual("Fail", failure.GetProperty("level").GetString());
        Assert.AreEqual("different", failure.GetProperty("message").GetString());
        Assert.Contains("DiagnosticsTests.cs", failure.GetProperty("location").GetString()!);
    }
}
