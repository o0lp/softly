namespace Softly.Tests.TestMethods;

[TestClass]
[TestCategory(TestTrait.Unit, TestTrait.Logging)]
public sealed class LogSafetyAndConcurrencyTests
{
    private static string Output(Action<StringWriter> run, AssertionOptions? options = null)
    {
        var writer = new StringWriter();
        using var scope = TestLogs.BeginScope(writer, options);
        run(writer);
        return writer.ToString();
    }

    [TestMethod]
    [TestCategory(TestTrait.Positive)]
    public void SensitiveQueryAndJsonValuesAreMasked()
    {
        var output = Output(_ =>
        {
            Assertions.Verify("https://x/api?user=a&password=hunter2&client_secret=abc&pw=zzz").Equals("other", "url");
            Assertions.Verify("{\"token\": \"s3cret\", \"name\": \"ok\"}").Equals("other", "json");
        });

        Assert.DoesNotContain("hunter2", output);
        Assert.DoesNotContain("abc&", output);
        Assert.DoesNotContain("zzz", output);
        Assert.DoesNotContain("s3cret", output);
        Assert.Contains("user=a", output);
        Assert.Contains("password=***", output);
    }

    [TestMethod]
    [TestCategory(TestTrait.Positive)]
    [DataRow("{\"tokens\":[\"a\",\"b]\"],\"id\":1}", "{\"tokens\":\"***\",\"id\":1}")]
    [DataRow("{\"password\":{\"value\":\"x\",\"old\":[{\"v\":\"y\\\"}\"}]},\"id\":1}", "{\"password\":\"***\",\"id\":1}")]
    [DataRow("{\"userPassword\":\"x\",\"api-keys\" : [1, 2]}", "{\"userPassword\":\"***\",\"api-keys\" : \"***\"}")]
    [DataRow("{\"id\":1,\"credentials\":{\"user\":\"a\",\"pin\":\"12", "{\"id\":1,\"credentials\":\"***\"")]
    [DataRow("\"{\\\"tokens\\\":[\\\"a\\\"],\\\"secret\\\":{\\\"v\\\":\\\"x\\\"},\\\"id\\\":1}\"", "\"{\\\"tokens\\\":\\\"***\\\",\\\"secret\\\":\\\"***\\\",\\\"id\\\":1}\"")]
    [DataRow("{\"token\":null,\"token_required\":true,\"secretary\":\"Ann\"}", "{\"token\":null,\"token_required\":true,\"secretary\":\"Ann\"}")]
    public void ASensitiveListOrObjectIsMaskedAsAWhole(string json, string expected)
    {
        var output = Output(_ => TestLogs.Log.Step(json));

        Assert.Contains(expected, output);
    }

    [TestMethod]
    [TestCategory(TestTrait.Positive)]
    [DataRow("Cookie: id=LEAK")]
    [DataRow("< Set-Cookie: id=LEAK; Path=/")]
    [DataRow("X-Api-Key: LEAK")]
    [DataRow("Password='LEAK'; Server=db")]
    [DataRow("Password=\"LEAK LEAK\"; Server=db")]
    [DataRow("{\"cookies\":[\"id=LEAK\"]}")]
    public void ASecretIsMaskedAfterTheLabelOfAValue(string value)
    {
        var output = Output(_ => Assertions.Verify(value).Equals("something else", "text"));

        Assert.DoesNotContain("LEAK", output);
        Assert.Contains("***", output);
    }

    [TestMethod]
    [TestCategory(TestTrait.Positive)]
    [DataRow("{\"user\":{\"password\":\"LEAK1\"},\"total\":1}", "{\"user\":{\"password\":\"LEAK2\"},\"total\":2}")]
    [DataRow("{\"tokens\":[\"LEAK1\"],\"total\":1}", "{\"tokens\":[\"LEAK2\"],\"total\":2}")]
    [DataRow("{\"credentials\":{\"first: name\":\"LEAK1\"},\"total\":1}", "{\"credentials\":{\"first: name\":\"LEAK2\"},\"total\":2}")]
    [DataRow("{\"api-key\":\"LEAK1\",\"total\":1}", "{\"total\":2}")]
    [DataRow("{\"Password\":111987,\"total\":1}", "{\"Password\":222987,\"total\":2}")]
    public void ASecretIsMaskedInTheListOfDifferences(string actual, string expected)
    {
        var output = Output(_ => actual.IsJsonEquivalentTo(expected, message: "account"));

        Assert.DoesNotContain("LEAK", output);
        Assert.DoesNotContain("987", output);
        Assert.Contains("***", output);
        Assert.Contains("$.total: expected 2, actual 1", output);
    }

    [TestMethod]
    [TestCategory(TestTrait.Positive)]
    public void ProseAboutSecretsStaysReadable() =>
        Assert.Contains("Cookies are on, and the password is short.", Output(_ => TestLogs.Log.Step("Cookies are on, and the password is short.")));

    [TestMethod]
    [TestCategory(TestTrait.Positive)]
    public void RedactionCanBeDisabledAndCustomised()
    {
        var plain = Output(_ => Assertions.Verify("password=hunter2").Equals("x", "plain"),
            new AssertionOptions { RedactSensitiveValues = false });
        var custom = Output(_ => Assertions.Verify("acct 12345").Equals("x", "custom"),
            new AssertionOptions { Redact = text => text.Replace("12345", "#####") });

        Assert.Contains("hunter2", plain);
        Assert.DoesNotContain("12345", custom);
    }

    [TestMethod]
    [TestCategory(TestTrait.Negative)]
    public void InvalidCustomRedactionMasksTextAndWritesWarning()
    {
        var throwing = Output(
            _ => Assertions.Verify("account number 123456").Equals("expected", "redactor throws"),
            new AssertionOptions { Redact = _ => throw new InvalidOperationException() });
        var nullResult = Output(
            _ => Assertions.Verify("account number 123456").Equals("expected", "redactor returns null"),
            new AssertionOptions { Redact = _ => null! });

        Assert.DoesNotContain("123456", throwing);
        Assert.DoesNotContain("123456", nullResult);
        Assert.Contains("affected text was masked", throwing);
        Assert.Contains("affected text was masked", nullResult);
        Assert.Contains("***", throwing);
        Assert.Contains("***", nullResult);
    }

    [TestMethod]
    [TestCategory(TestTrait.Negative)]
    public void MaximumDetailLengthMustNotBeNegative()
    {
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => new AssertionOptions { MaxDetailLength = -1 });
    }

    [TestMethod]
    [TestCategory(TestTrait.Positive)]
    public void LongDetailsAreTruncated()
    {
        var output = Output(_ => Assertions.Verify(new string('a', 5000)).Equals("b", "long"),
            new AssertionOptions { MaxDetailLength = 100 });

        Assert.Contains("[truncated", output);
        Assert.IsLessThan(2000, output.Length);
    }

    [TestMethod]
    [TestCategory(TestTrait.Positive)]
    public async Task ParallelTestsKeepIsolatedLogs()
    {
        var tasks = Enumerable.Range(0, 32).Select(index => Task.Run(async () =>
        {
            using var scope = TestLogs.BeginScope(TextWriter.Null);
            await Task.Yield();
            Assertions.Verify(index).Equals(index + 1, $"failing {index}");
            await Task.Delay(1);
            Assertions.Verify(index).Equals(index, $"passing {index}");
            var summary = Assertions.TakeSummary();
            return (summary.Failed, summary.Passed);
        }));

        var results = await Task.WhenAll(tasks);

        Assert.IsTrue(results.All(result => result == (1, 1)));
    }

    [TestMethod]
    [TestCategory(TestTrait.Positive)]
    public async Task ScopeDisposalIsIndependentAcrossExecutionContexts()
    {
        var previous = TestLogs.Log;
        using var scope = TestLogs.BeginScope();

        await Task.Run(() =>
        {
            scope.Dispose();
            Assert.AreSame(previous, TestLogs.Log);
            scope.Dispose();
            Assert.AreSame(previous, TestLogs.Log);
        });

        Assert.AreSame(scope.Log, TestLogs.Log);
        scope.Log.ThrowIfFailed();
        scope.Dispose();
        Assert.AreSame(previous, TestLogs.Log);
    }

    [TestMethod]
    [TestCategory(TestTrait.Positive)]
    public void ScopeDisposalRemainsIdempotentWhenNestedOrDisposedOutOfOrder()
    {
        var previous = TestLogs.Log;
        var outer = TestLogs.BeginScope();
        var inner = TestLogs.BeginScope();

        outer.Dispose();
        Assert.AreSame(previous, TestLogs.Log);
        outer.Dispose();
        Assert.AreSame(previous, TestLogs.Log);
        inner.Dispose();
        Assert.AreSame(outer.Log, TestLogs.Log);
        inner.Dispose();
        Assert.AreSame(outer.Log, TestLogs.Log);

        TestLogs.Log = previous;
        outer.Log.ThrowIfFailed();
        inner.Log.ThrowIfFailed();
    }
}
