using Softly.AssertionsHelpers.Interfaces;

namespace Softly.Tests.TestMethods;

[TestClass]
[TestCategory(TestTrait.Unit, TestTrait.HttpStatus)]
public sealed class AssertionsStatusCodesTests
{
    public TestContext TestContext { get; set; } = null!;

    [TestInitialize]
    public void InitializeSoftly() => SoftlyMSTestLifecycle.Initialize(TestContext);

    [TestCleanup]
    public void CleanupSoftly() => SoftlyMSTestLifecycle.Cleanup();

    [TestMethod]
    [TestCategory(TestTrait.Positive)]
    public void HttpStatusAssertionsCoverStatusClassesAndInclusiveRanges()
    {
        HttpStatusCode.Created.IsSuccessStatus("created is success");
        HttpStatusCode.MovedPermanently.IsRedirectionStatus("moved is redirect");
        HttpStatusCode.BadRequest.IsClientErrorStatus("bad request is client error");
        HttpStatusCode.InternalServerError.IsServerErrorStatus("500 is server error");
        HttpStatusCode.Accepted.IsStatusInRange(HttpStatusCode.OK, HttpStatusCode.NoContent, "inclusive status range");
    }

    [TestMethod]
    [TestCategory(TestTrait.Positive)]
    public void ExactStatusCodeEqualityPasses()
    {
        HttpStatusCode.Accepted.IsEqualTo(HttpStatusCode.Accepted, "same status");
    }

    [TestMethod]
    [TestCategory(TestTrait.Negative)]
    public void ExactStatusCodeEqualityFailsForDifferentStatuses()
    {
        using var scope = TestLogs.BeginScope(new TestContextLogWriter(TestContext));
        HttpStatusCode.OK.IsEqualTo(HttpStatusCode.Created, "different status");
        ((Action)scope.Log.ThrowIfFailed).ThrowsExactly<SoftlyException>("different status fails equality", new AssertionOptions { FailHard = true });
    }

    [TestMethod]
    [TestCategory(TestTrait.Positive)]
    public void IsOkPassesAndReturnsTheOriginalStatus()
    {
        HttpStatusCode.OK.IsOk("OK status").IsEqualTo(HttpStatusCode.OK, "returned status");
    }

    [TestMethod]
    [TestCategory(TestTrait.Negative)]
    public void IsOkRecordsNonOkSuccessStatusAsFailure()
    {
        var output = new StringWriter(new StringBuilder());
        using var scope = TestLogs.BeginScope(new TestContextLogWriter(TestContext, output));
        HttpStatusCode.Created.IsOk("expected OK");

        var failureCount = scope.Log.AssertionFailCount;
        var assertionOutput = output.ToString();
        failureCount.IsEqualTo(1, "one recorded failure", new AssertionOptions { FailHard = true });
        assertionOutput.ContainsText("expected OK", "failure message", new AssertionOptions { FailHard = true });
        ((Action)scope.Log.ThrowIfFailed).ThrowsExactly<SoftlyException>("non-OK status fails", new AssertionOptions { FailHard = true });
    }

    [TestMethod]
    [TestCategory(TestTrait.Negative)]
    public void IsOkHonorsFailHardOptions()
    {
        using var scope = TestLogs.BeginScope(new TestContextLogWriter(TestContext));
        ((Action)(() => HttpStatusCode.NotFound.IsOk("not OK", new AssertionOptions { FailHard = true })))
            .ThrowsExactly<SoftlyException>("fail-hard status assertion", new AssertionOptions { FailHard = true });
    }

    [TestMethod]
    [DataRow("IsContinue", 100)]
    [DataRow("IsSwitchingProtocols", 101)]
    [DataRow("IsProcessing", 102)]
    [DataRow("IsEarlyHints", 103)]
    [DataRow("IsUploadResumptionSupported", 104)]
    [DataRow("IsOk", 200)]
    [DataRow("IsCreated", 201)]
    [DataRow("IsAccepted", 202)]
    [DataRow("IsNonAuthoritativeInformation", 203)]
    [DataRow("IsNoContent", 204)]
    [DataRow("IsResetContent", 205)]
    [DataRow("IsPartialContent", 206)]
    [DataRow("IsMultiStatus", 207)]
    [DataRow("IsAlreadyReported", 208)]
    [DataRow("IsIMUsed", 226)]
    [DataRow("IsMultipleChoices", 300)]
    [DataRow("IsMovedPermanently", 301)]
    [DataRow("IsFound", 302)]
    [DataRow("IsSeeOther", 303)]
    [DataRow("IsNotModified", 304)]
    [DataRow("IsUseProxy", 305)]
    [DataRow("IsUnused", 306)]
    [DataRow("IsTemporaryRedirect", 307)]
    [DataRow("IsPermanentRedirect", 308)]
    [DataRow("IsBadRequest", 400)]
    [DataRow("IsUnauthorized", 401)]
    [DataRow("IsPaymentRequired", 402)]
    [DataRow("IsForbidden", 403)]
    [DataRow("IsNotFound", 404)]
    [DataRow("IsMethodNotAllowed", 405)]
    [DataRow("IsNotAcceptable", 406)]
    [DataRow("IsProxyAuthenticationRequired", 407)]
    [DataRow("IsRequestTimeout", 408)]
    [DataRow("IsConflict", 409)]
    [DataRow("IsGone", 410)]
    [DataRow("IsLengthRequired", 411)]
    [DataRow("IsPreconditionFailed", 412)]
    [DataRow("IsContentTooLarge", 413)]
    [DataRow("IsUriTooLong", 414)]
    [DataRow("IsUnsupportedMediaType", 415)]
    [DataRow("IsRangeNotSatisfiable", 416)]
    [DataRow("IsExpectationFailed", 417)]
    [DataRow("IsImATeapot", 418)]
    [DataRow("IsMisdirectedRequest", 421)]
    [DataRow("IsUnprocessableContent", 422)]
    [DataRow("IsLocked", 423)]
    [DataRow("IsFailedDependency", 424)]
    [DataRow("IsTooEarly", 425)]
    [DataRow("IsUpgradeRequired", 426)]
    [DataRow("IsPreconditionRequired", 428)]
    [DataRow("IsTooManyRequests", 429)]
    [DataRow("IsRequestHeaderFieldsTooLarge", 431)]
    [DataRow("IsUnavailableForLegalReasons", 451)]
    [DataRow("IsInternalServerError", 500)]
    [DataRow("IsNotImplemented", 501)]
    [DataRow("IsBadGateway", 502)]
    [DataRow("IsServiceUnavailable", 503)]
    [DataRow("IsGatewayTimeout", 504)]
    [DataRow("IsHttpVersionNotSupported", 505)]
    [DataRow("IsVariantAlsoNegotiates", 506)]
    [DataRow("IsInsufficientStorage", 507)]
    [DataRow("IsLoopDetected", 508)]
    [DataRow("IsNotExtended", 510)]
    [DataRow("IsNetworkAuthenticationRequired", 511)]
    [DataRow("IsAmbiguous", 300)]
    [DataRow("IsMoved", 301)]
    [DataRow("IsRedirect", 302)]
    [DataRow("IsRedirectMethod", 303)]
    [DataRow("IsRedirectKeepVerb", 307)]
    [DataRow("IsRequestEntityTooLarge", 413)]
    [DataRow("IsRequestUriTooLong", 414)]
    [DataRow("IsRequestedRangeNotSatisfiable", 416)]
    [DataRow("IsUnprocessableEntity", 422)]
    public void NamedStatusChecksCompareExactCodes(string methodName, int expected)
    {
        var method = typeof(HttpStatusCodeExtensions).GetMethod(methodName) ?? typeof(AssertionExtensions).GetMethod(methodName)!;
        var assertion = method.CreateDelegate<Func<HttpStatusCode, string, AssertionOptions?, HttpStatusCode>>();
        var output = new StringWriter(new StringBuilder());
        int passed;
        int failed;
        HttpStatusCode returned;
        using (var scope = TestLogs.BeginScope(new TestContextLogWriter(TestContext, output)))
        {
            returned = assertion((HttpStatusCode)expected, methodName, null);
            assertion((HttpStatusCode)999, methodName, null);
            InvokeExplicitStatusCheck(methodName, (HttpStatusCode)expected, scope.Log);
            InvokeExplicitStatusCheck(methodName, (HttpStatusCode)999, scope.Log);
            passed = scope.Log.PassCount;
            failed = scope.Log.AssertionFailCount;
        }

        returned.IsEqualTo((HttpStatusCode)expected, "returns the actual status");
        passed.IsEqualTo(2, "expected status passed in both APIs");
        failed.IsEqualTo(2, "different status failed in both APIs");
        output.ToString().ContainsText(methodName, "failure label");
    }

    private static void InvokeExplicitStatusCheck(string methodName, HttpStatusCode status, BaseLog log)
    {
        var assertions = Assertions.Verify(status, log);
        var method = typeof(IAssertionsStatusCodes).GetMethod(methodName);
        if (method is not null)
        {
            method.Invoke(assertions, [methodName]);
        } else
        {
            typeof(StatusCodeAssertionExtensions).GetMethod(methodName)!.Invoke(null, [assertions, methodName]);
        }
    }

    [TestMethod]
    public void InformationalRangeIncludesBoundariesAndRejectsOtherClasses()
    {
        ((HttpStatusCode)100).IsInformationalStatus();
        ((HttpStatusCode)199).IsInformationalStatus();
        Assertions.Verify((HttpStatusCode)100).IsInformational();
        Assertions.Verify((HttpStatusCode)199).IsInformational();
        using var scope = TestLogs.BeginScope(new TestContextLogWriter(TestContext));
        ((HttpStatusCode)99).IsInformationalStatus("below informational");
        HttpStatusCode.OK.IsInformationalStatus("above informational");
        Assertions.Verify(HttpStatusCode.OK).IsInformational("above informational");
        ((Action)scope.Log.ThrowIfFailed).ThrowsExactly<SoftlyException>("outside informational class", new AssertionOptions { FailHard = true });
    }

    [TestMethod]
    public void ExplicitStatusExtensionsValidateNullAndHonorFailHard()
    {
        ((Action)(() => StatusCodeAssertionExtensions.IsTooEarly(null!)))
            .ThrowsExactly<ArgumentNullException>("null status assertion");
        ((Action)(() => StatusCodeAssertionExtensions.IsInformational(null!)))
            .ThrowsExactly<ArgumentNullException>("null informational assertion");

        using var scope = TestLogs.BeginScope(new TestContextLogWriter(TestContext));
        ((Action)(() => Assertions.Verify(HttpStatusCode.OK, failHard: true).IsTooEarly("expected 425")))
            .ThrowsExactly<SoftlyException>("explicit fail-hard status", new AssertionOptions { FailHard = true });
    }

    [TestMethod]
    public void NamedStatusChecksPreserveCallerExpressionAndFailHard()
    {
        var output = new StringWriter(new StringBuilder());
        using var scope = TestLogs.BeginScope(new TestContextLogWriter(TestContext, output));
        var responseStatus = HttpStatusCode.OK;
        responseStatus.IsTooEarly();
        output.ToString().ContainsText("Message: responseStatus", "caller expression", new AssertionOptions { FailHard = true });
        ((Action)(() => responseStatus.IsTooEarly("expected 425", new AssertionOptions { FailHard = true })))
            .ThrowsExactly<SoftlyException>("fluent fail-hard status", new AssertionOptions { FailHard = true });
    }

    [TestMethod]
    [TestCategory(TestTrait.Positive)]
    public void SuccessRangeIncludesBothBoundaryCodes()
    {
        HttpStatusCode.OK.IsSuccessStatus("lower success boundary");
        HttpStatusCode.IMUsed.IsSuccessStatus("upper success boundary");
    }

    [TestMethod]
    [TestCategory(TestTrait.Negative)]
    public void SuccessRangeRejectsCodesOutsideItsClass()
    {
        using var scope = TestLogs.BeginScope(new TestContextLogWriter(TestContext));
        ((HttpStatusCode)199).IsSuccessStatus("below success class");
        HttpStatusCode.MultipleChoices.IsSuccessStatus("above success class");
        ((Action)scope.Log.ThrowIfFailed).ThrowsExactly<SoftlyException>("codes outside the success class fail", new AssertionOptions { FailHard = true });
    }

    [TestMethod]
    [TestCategory(TestTrait.Positive)]
    public void RedirectAndClientErrorUpperBoundariesAreIncluded()
    {
        ((HttpStatusCode)399).IsRedirectionStatus("last redirect status");
        ((HttpStatusCode)499).IsClientErrorStatus("last client error status");
    }

    [TestMethod]
    [TestCategory(TestTrait.Negative)]
    public void ServerErrorAssertionRejectsNonServerStatus()
    {
        using var scope = TestLogs.BeginScope(new TestContextLogWriter(TestContext));
        HttpStatusCode.BadRequest.IsServerErrorStatus("client status is not server error");
        ((Action)scope.Log.ThrowIfFailed).ThrowsExactly<SoftlyException>("client errors are not server errors", new AssertionOptions { FailHard = true });
    }

    [TestMethod]
    [TestCategory(TestTrait.Positive)]
    public void CustomStatusCodesAreComparedByNumericValue()
    {
        ((HttpStatusCode)218).IsStatusInRange((HttpStatusCode)210, (HttpStatusCode)220, "custom range");
    }

    [TestMethod]
    [TestCategory(TestTrait.Negative)]
    public void StatusRangeRejectsValueAboveMaximum()
    {
        using var scope = TestLogs.BeginScope(new TestContextLogWriter(TestContext));
        HttpStatusCode.NoContent.IsStatusInRange(HttpStatusCode.OK, HttpStatusCode.Created, "above range");
        ((Action)scope.Log.ThrowIfFailed).ThrowsExactly<SoftlyException>("code above the range fails", new AssertionOptions { FailHard = true });
    }

    [TestMethod]
    [TestCategory(TestTrait.Negative)]
    public void ReversedStatusRangeThrowsArgumentException()
    {
        ((Action)(() => HttpStatusCode.OK.IsStatusInRange(HttpStatusCode.Created, HttpStatusCode.OK, "reversed range")))
            .ThrowsExactly<ArgumentException>("reversed status range", new AssertionOptions { FailHard = true });
    }
}
