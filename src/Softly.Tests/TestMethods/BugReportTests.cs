namespace Softly.Tests.TestMethods;

/// <summary>These change settings of the whole process, so they do not run beside other tests.</summary>
[TestClass]
[DoNotParallelize]
public class BugReportTests
{
    private static readonly string[] CiVariables =
    [
        "GITHUB_ACTIONS", "GITHUB_SERVER_URL", "GITHUB_REPOSITORY", "GITHUB_SHA", "GITHUB_RUN_ID", "GITHUB_REF_NAME", "GITHUB_HEAD_REF", "GITHUB_WORKSPACE",
        "TF_BUILD", "BUILD_REPOSITORY_NAME", "BUILD_SOURCEBRANCHNAME", "SYSTEM_PULLREQUEST_SOURCEBRANCH", "BUILD_SOURCEVERSION", "SYSTEM_COLLECTIONURI", "SYSTEM_TEAMPROJECT", "BUILD_BUILDID", "BUILD_SOURCESDIRECTORY",
        "GITLAB_CI", "CI_PROJECT_PATH", "CI_COMMIT_REF_NAME", "CI_COMMIT_SHA", "CI_JOB_URL", "CI_PROJECT_DIR", "CI_PROJECT_URL",
        "JENKINS_URL", "BRANCH_NAME", "GIT_BRANCH", "GIT_COMMIT", "BUILD_URL", "WORKSPACE",
        BugReport.EnabledVariable, BugReport.FileVariable
    ];

    private readonly Dictionary<string, string?> _previous = [];

    [TestInitialize]
    public void ForgetTheRealBuild()
    {
        foreach (var variable in CiVariables)
        {
            _previous[variable] = Environment.GetEnvironmentVariable(variable);
            Environment.SetEnvironmentVariable(variable, null);
        }
    }

    [TestCleanup]
    public void RestoreTheRealBuild()
    {
        BugReport.Enabled = null;
        BugReport.FilePath = null;
        foreach (var variable in _previous)
        {
            Environment.SetEnvironmentVariable(variable.Key, variable.Value);
        }
    }

    [TestMethod]
    public void AReportHasEverythingToFileABug()
    {
        var log = NewLog();
        log.Step("Sign in as a customer");
        log.Step("Put a chair\r\nin the cart");
        In(log, () => 100.00m.IsEqualTo(108.00m, "Order total"));

        var report = Lines(BugReport.Create(log, new BugReportInfo { TestName = "Shop.Tests.CartTests.AddsTax", TestCommand = "dotnet test --filter \"FullyQualifiedName=Shop.Tests.CartTests.AddsTax\"" }));

        Assert.AreEqual("# CartTests.AddsTax: Order total (expected 108.00, but was 100.00)", report[0]);
        CollectionAssert.Contains(report, "- **Test:** `Shop.Tests.CartTests.AddsTax`");
        CollectionAssert.Contains(report, "1. Sign in as a customer");
        CollectionAssert.Contains(report, "2. Put a chair in the cart");
        CollectionAssert.Contains(report, "3. To do all of this automatically, run the test: `dotnet test --filter \"FullyQualifiedName=Shop.Tests.CartTests.AddsTax\"`");
        CollectionAssert.IsSubsetOf(new[] { "## Expected result", "Order total: `108.00`", "## Actual result", "Order total: `100.00`", "## Environment" }, report);
        Assert.IsTrue(report.Exists(line => line.StartsWith("Checked at ", StringComparison.Ordinal) && line.Contains("BugReportTests.cs:", StringComparison.Ordinal)));
        Assert.IsTrue(report.Exists(line => line.StartsWith("- **Runtime:** .NET", StringComparison.Ordinal)));
    }

    [TestMethod]
    public void EveryFailureIsListedUpToALimit()
    {
        var log = NewLog();
        for (var number = 1; number <= 22; number++)
        {
            In(log, () => number.IsEqualTo(0, $"check {number}"));
        }

        var report = BugReport.Create(log);

        StringAssert.StartsWith(report, "# check 1 (expected 0, but was 1) and 21 more");
        StringAssert.Contains(report, "## Failure 2 of 22: check 2");
        StringAssert.Contains(report, "**Actual:** `20`");
        Assert.IsFalse(report.Contains("check 21", StringComparison.Ordinal));
        StringAssert.Contains(report, "2 more failures are in the log of the test.");
    }

    [TestMethod]
    public void LongAndMultilineValuesGoInACodeBlockThatTheyCannotEnd()
    {
        var log = NewLog();
        In(log, () => "first\n````\nlast".IsEqualTo("short `code`", "page"));
        log.AddReportSection("Page", () => new string('x', 9000));

        var report = BugReport.Create(log).Replace("\r", string.Empty, StringComparison.Ordinal);

        StringAssert.Contains(report, "page: `` short `code` ``");
        StringAssert.Contains(report, "page:\n\n`````text\nfirst\n````\nlast\n`````");
        StringAssert.Contains(report, "... (1000 more characters)");
    }

    [TestMethod]
    public void RepeatedStepsAreCountedAndManyStepsAreShortened()
    {
        var log = NewLog();
        log.Step("Open the page");
        log.Step("Refresh");
        log.Step("Refresh");
        log.Step("Refresh");
        for (var number = 1; number <= 40; number++)
        {
            log.Step($"Click {number}");
        }

        var report = Lines(BugReport.Create(log));

        CollectionAssert.Contains(report, "2. Refresh (3 times in a row)");
        CollectionAssert.Contains(report, "15. Click 13");
        CollectionAssert.Contains(report, "16. (12 more steps, which are in the log of the test)");
        CollectionAssert.Contains(report, "28. Click 26");
        CollectionAssert.Contains(report, "42. Click 40");
    }

    [TestMethod]
    public void SecretsAreMaskedInEveryPart()
    {
        const string secret = "hunter2";
        var log = NewLog(new AssertionOptions { Redact = text => text.Replace("ACME-77", "[customer]", StringComparison.Ordinal) });
        log.Step($"Open https://shop.test/?token={secret}");
        log.AddReportSection("Response", () => $"Set-Cookie: id={secret}\nhttps://user:{secret}@shop.test\n{{\"password\":\"{secret}\"}}\nACME-77");
        log.AddReportSection("Token", () => $"eyJhbGciOiJIUzI1NiJ9.eyJzdWIiOiIxIn0.{secret}");

        var report = BugReport.Create(log, new BugReportInfo { TestName = $"T(password={secret})", ErrorMessage = $"no access, password={secret}", ErrorStackTrace = $"at Shop.Run(token={secret})" });

        Assert.IsFalse(report.Contains(secret, StringComparison.Ordinal), report);
        Assert.IsFalse(report.Contains("ACME-77", StringComparison.Ordinal), report);
        StringAssert.Contains(report, "[customer]");
    }

    [TestMethod]
    public void AnExceptionIsReportedWithItsLineAndWithoutTheCallsOfTheFramework()
    {
        var report = BugReport.Create(NewLog(), new BugReportInfo
        {
            TestName = "Shop.CartTests.Opens",
            ErrorMessage = "InvalidOperationException: no cart\nmore",
            ErrorStackTrace = "   at Shop.Cart.Open() in /home/maria/shop/Cart.cs:line 7\n   at System.Text.Json.X()\n   at Shop.CartTests.Opens() in /_/tests/CartTests.cs:line 9\n   at System.Reflection.MethodBaseInvoker.Invoke()"
        }).Replace("\r", string.Empty, StringComparison.Ordinal);

        StringAssert.StartsWith(report, "# CartTests.Opens: InvalidOperationException: no cart\n");
        StringAssert.Contains(report, "The test finishes without an error.");
        StringAssert.Contains(report, "Thrown at `Cart.cs:7`.");
        StringAssert.Contains(report, "at Shop.Cart.Open() in Cart.cs:7\nat System.Text.Json.X()\nat Shop.CartTests.Opens() in tests/CartTests.cs:9\n```");
        Assert.IsFalse(report.Contains("maria", StringComparison.Ordinal));
    }

    [TestMethod]
    public void AFailureThatAlreadyStoppedTheTestIsNotListedTwice()
    {
        var log = NewLog();
        var error = Assert.ThrowsExactly<SoftlyException>(() => In(log, () => 1.IsEqualTo(2, "chairs", new AssertionOptions { FailHard = true })));

        var report = BugReport.Create(log, new BugReportInfo { ErrorMessage = $"SoftlyException: {error.Message}" });

        Assert.IsFalse(report.Contains("stopped with an error", StringComparison.Ordinal));
        StringAssert.Contains(report, "## Expected result");
    }

    [TestMethod]
    public void AFailureWithoutExpectedAndActualShowsItsReason()
    {
        var log = NewLog();
        log.Fail(null, new ErrorMessage("the disk is full"), false);

        var report = Lines(BugReport.Create(log));

        Assert.AreEqual("# Test failed", report[0]);
        CollectionAssert.Contains(report, "Test failed: `the disk is full`");
        CollectionAssert.DoesNotContain(report, "## Expected result");
    }

    [TestMethod]
    [DataRow("GITHUB_ACTIONS=true;GITHUB_SERVER_URL=https://github.com;GITHUB_REPOSITORY=acme/shop;GITHUB_SHA=abc;GITHUB_RUN_ID=7;GITHUB_REF_NAME=9/merge;GITHUB_HEAD_REF=fix;GITHUB_WORKSPACE=/work", "https://github.com/acme/shop/actions/runs/7 (GitHub Actions)", "fix", "[`tests/A B.cs:3`](https://github.com/acme/shop/blob/abc/tests/A%20B.cs#L3)")]
    [DataRow("TF_BUILD=True;BUILD_REPOSITORY_NAME=shop;BUILD_SOURCEBRANCHNAME=main;BUILD_SOURCEVERSION=abc;SYSTEM_COLLECTIONURI=https://dev.azure.com/acme/;SYSTEM_TEAMPROJECT=My Shop;BUILD_BUILDID=7;BUILD_SOURCESDIRECTORY=/work", "https://dev.azure.com/acme/My%20Shop/_build/results?buildId=7 (Azure Pipelines)", "main", "`tests/A B.cs:3`")]
    [DataRow("GITLAB_CI=true;CI_PROJECT_PATH=acme/shop;CI_COMMIT_REF_NAME=main;CI_COMMIT_SHA=abc;CI_JOB_URL=https://gitlab.com/acme/shop/-/jobs/7;CI_PROJECT_DIR=/work/;CI_PROJECT_URL=https://gitlab.com/acme/shop", "https://gitlab.com/acme/shop/-/jobs/7 (GitLab CI)", "main", "[`tests/A B.cs:3`](https://gitlab.com/acme/shop/-/blob/abc/tests/A%20B.cs#L3)")]
    [DataRow("JENKINS_URL=https://ci.test/;GIT_BRANCH=main;GIT_COMMIT=abc;BUILD_URL=https://ci.test/job/7/;WORKSPACE=/work", "https://ci.test/job/7/ (Jenkins)", "main", "`tests/A B.cs:3`")]
    public void TheBuildIsLinkedOnEachCiSystem(string variables, string build, string branch, string location)
    {
        foreach (var variable in variables.Split(';'))
        {
            Environment.SetEnvironmentVariable(variable.Split('=')[0], variable.Substring(variable.IndexOf('=', StringComparison.Ordinal) + 1));
        }

        var report = Lines(BugReport.Create(NewLog(), new BugReportInfo { ErrorMessage = "broke", ErrorStackTrace = "at T() in /work/tests/A B.cs:line 3" }));

        CollectionAssert.Contains(report, $"- **Build:** {build}");
        CollectionAssert.Contains(report, $"- **Branch:** {branch}");
        CollectionAssert.Contains(report, "- **Commit:** abc");
        CollectionAssert.Contains(report, $"Thrown at {location}.");
    }

    [TestMethod]
    public void TheTestedSystemAndEvidenceAreListed()
    {
        var file = Path.GetTempFileName();
        var log = NewLog();
        log.AddResultFilePath(file);
        log.AddReportSection("Empty", () => null);
        log.AddReportSection("Broken", () => throw new InvalidOperationException("secret"));
        BugReport.SetEnvironment("Shop version", "1");
        BugReport.SetEnvironment("Shop version", "2.3");
        try
        {
            var report = Lines(BugReport.Create(log));

            CollectionAssert.Contains(report, "- **Shop version:** 2.3");
            CollectionAssert.Contains(report, $"- `{Path.GetFileName(file)}`");
            CollectionAssert.Contains(report, "This part could not be read (InvalidOperationException).");
            CollectionAssert.DoesNotContain(report, "## Empty");
        } finally
        {
            BugReport.SetEnvironment("Shop version", null);
            File.Delete(file);
        }

        CollectionAssert.DoesNotContain(Lines(BugReport.Create(log)), "- **Shop version:** 2.3");
    }

    [TestMethod]
    public void AFailedTestThrowsTheReportBetweenItsMarkers()
    {
        var log = NewLog();
        In(log, () => 1.IsEqualTo(2, "chairs"));

        var message = Assert.ThrowsExactly<SoftlyException>(() => log.ThrowIfFailed(new BugReportInfo { TestName = "A.B.C" })).Message;

        StringAssert.StartsWith(message, "1 soft assertion(s) failed.");
        Assert.IsTrue(message.IndexOf(BugReport.StartMarker, StringComparison.Ordinal) < message.IndexOf("# B.C: chairs", StringComparison.Ordinal));
        StringAssert.EndsWith(message, BugReport.EndMarker);
    }

    [TestMethod]
    [DataRow("false")]
    [DataRow("0")]
    public void TheShortListIsStillAvailable(string value)
    {
        Environment.SetEnvironmentVariable(BugReport.EnabledVariable, value);
        var output = new StringWriter();
        var log = new BaseLog(output: output);
        In(log, () => 1.IsEqualTo(2, "chairs"));

        var message = Assert.ThrowsExactly<SoftlyException>(() => log.ThrowIfFailed(new BugReportInfo())).Message;
        log.WriteBugReport(new BugReportInfo());

        StringAssert.Contains(message, "[FAIL]");
        Assert.IsFalse($"{message}{output}".Contains("BUG REPORT", StringComparison.Ordinal));
        BugReport.Enabled = true;
        Assert.IsTrue(BugReport.IsEnabled);
    }

    [TestMethod]
    public void AnIntegrationWithoutTestDetailsKeepsTheShortListUntilItAsksForReports()
    {
        var log = NewLog();
        In(log, () => 1.IsEqualTo(2, "chairs"));

        StringAssert.Contains(Assert.ThrowsExactly<SoftlyException>(log.ThrowIfFailed).Message, "[FAIL]");
        Environment.SetEnvironmentVariable(BugReport.EnabledVariable, "true");
        StringAssert.Contains(Assert.ThrowsExactly<SoftlyException>(log.ThrowIfFailed).Message, BugReport.StartMarker);
    }

    [TestMethod]
    public void ReportsAreAddedToTheFileOfTheBuild()
    {
        var file = Path.GetTempFileName();
        File.WriteAllText(file, "# Build\n");
        Environment.SetEnvironmentVariable(BugReport.FileVariable, file);
        try
        {
            Parallel.For(0, 20, number =>
            {
                var log = NewLog();
                log.WriteBugReport(new BugReportInfo { TestName = $"A.B.Test{number}", ErrorMessage = "broke ```" });
            });

            var text = File.ReadAllText(file).Replace("\r", string.Empty, StringComparison.Ordinal);
            StringAssert.StartsWith(text, "# Build\n### ");
            Assert.AreEqual(20, text.Split("````markdown\n# B.Test").Length - 1);
        } finally
        {
            File.Delete(file);
        }
    }

    [TestMethod]
    public void AFileThatCannotBeWrittenIsAWarningAndKeepsTheFailure()
    {
        BugReport.FilePath = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"), "missing", "report.md");
        var log = NewLog();
        In(log, () => 1.IsEqualTo(2, "chairs"));

        var message = Assert.ThrowsExactly<SoftlyException>(() => log.ThrowIfFailed(new BugReportInfo())).Message;

        StringAssert.Contains(message, "chairs");
        Assert.AreEqual(1, log.WarningCount);
    }

    [TestMethod]
    public void StepsAreInTheLogToo()
    {
        var output = new StringWriter();
        var log = new BaseLog(output: output);

        log.Step("Open the cart");

        StringAssert.Contains(output.ToString(), "[STEP 1] Open the cart");
        CollectionAssert.AreEqual(new[] { "Open the cart" }, log.GetSteps());
        StringAssert.Contains(log.ToReport(), "[STEP 1] Open the cart");
        Assert.ThrowsExactly<ArgumentException>(() => log.Step(string.Empty));
    }

    private static void In(BaseLog log, Action assertion)
    {
        var previous = TestLogs.Log;
        TestLogs.Log = log;
        try
        {
            assertion();
        } finally
        {
            TestLogs.Log = previous;
        }
    }

    private static BaseLog NewLog(AssertionOptions? options = null) => new(output: TextWriter.Null, assertionOptions: options);

    private static List<string> Lines(string report) => [.. report.Split('\n').Select(line => line.TrimEnd('\r'))];
}
