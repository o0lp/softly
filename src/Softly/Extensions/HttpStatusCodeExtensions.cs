namespace Softly.Extensions;

/// <summary>Fluent assertions for individual HTTP status codes.</summary>
public static class HttpStatusCodeExtensions
{
    /// <summary>Asserts that an HTTP status code is informational (1xx).</summary>
    public static HttpStatusCode IsInformationalStatus(this HttpStatusCode actual, [CallerArgumentExpression(nameof(actual))] string message = "", AssertionOptions? options = null) => actual.IsStatusInRange((HttpStatusCode)100, (HttpStatusCode)199, message, options);

    /// <summary>Asserts HTTP 100 Continue.</summary>
    public static HttpStatusCode IsContinue(this HttpStatusCode actual, [CallerArgumentExpression(nameof(actual))] string message = "", AssertionOptions? options = null) => actual.IsEqualTo((HttpStatusCode)100, message, options);
    /// <summary>Asserts HTTP 101 Switching Protocols.</summary>
    public static HttpStatusCode IsSwitchingProtocols(this HttpStatusCode actual, [CallerArgumentExpression(nameof(actual))] string message = "", AssertionOptions? options = null) => actual.IsEqualTo((HttpStatusCode)101, message, options);
    /// <summary>Asserts HTTP 102 Processing.</summary>
    public static HttpStatusCode IsProcessing(this HttpStatusCode actual, [CallerArgumentExpression(nameof(actual))] string message = "", AssertionOptions? options = null) => actual.IsEqualTo((HttpStatusCode)102, message, options);
    /// <summary>Asserts HTTP 103 Early Hints.</summary>
    public static HttpStatusCode IsEarlyHints(this HttpStatusCode actual, [CallerArgumentExpression(nameof(actual))] string message = "", AssertionOptions? options = null) => actual.IsEqualTo((HttpStatusCode)103, message, options);
    /// <summary>Asserts HTTP 104 Upload Resumption Supported, a temporary registration.</summary>
    public static HttpStatusCode IsUploadResumptionSupported(this HttpStatusCode actual, [CallerArgumentExpression(nameof(actual))] string message = "", AssertionOptions? options = null) => actual.IsEqualTo((HttpStatusCode)104, message, options);
    /// <summary>Asserts HTTP 201 Created.</summary>
    public static HttpStatusCode IsCreated(this HttpStatusCode actual, [CallerArgumentExpression(nameof(actual))] string message = "", AssertionOptions? options = null) => actual.IsEqualTo((HttpStatusCode)201, message, options);
    /// <summary>Asserts HTTP 202 Accepted.</summary>
    public static HttpStatusCode IsAccepted(this HttpStatusCode actual, [CallerArgumentExpression(nameof(actual))] string message = "", AssertionOptions? options = null) => actual.IsEqualTo((HttpStatusCode)202, message, options);
    /// <summary>Asserts HTTP 203 Non-Authoritative Information.</summary>
    public static HttpStatusCode IsNonAuthoritativeInformation(this HttpStatusCode actual, [CallerArgumentExpression(nameof(actual))] string message = "", AssertionOptions? options = null) => actual.IsEqualTo((HttpStatusCode)203, message, options);
    /// <summary>Asserts HTTP 204 No Content.</summary>
    public static HttpStatusCode IsNoContent(this HttpStatusCode actual, [CallerArgumentExpression(nameof(actual))] string message = "", AssertionOptions? options = null) => actual.IsEqualTo((HttpStatusCode)204, message, options);
    /// <summary>Asserts HTTP 205 Reset Content.</summary>
    public static HttpStatusCode IsResetContent(this HttpStatusCode actual, [CallerArgumentExpression(nameof(actual))] string message = "", AssertionOptions? options = null) => actual.IsEqualTo((HttpStatusCode)205, message, options);
    /// <summary>Asserts HTTP 206 Partial Content.</summary>
    public static HttpStatusCode IsPartialContent(this HttpStatusCode actual, [CallerArgumentExpression(nameof(actual))] string message = "", AssertionOptions? options = null) => actual.IsEqualTo((HttpStatusCode)206, message, options);
    /// <summary>Asserts HTTP 207 Multi-Status.</summary>
    public static HttpStatusCode IsMultiStatus(this HttpStatusCode actual, [CallerArgumentExpression(nameof(actual))] string message = "", AssertionOptions? options = null) => actual.IsEqualTo((HttpStatusCode)207, message, options);
    /// <summary>Asserts HTTP 208 Already Reported.</summary>
    public static HttpStatusCode IsAlreadyReported(this HttpStatusCode actual, [CallerArgumentExpression(nameof(actual))] string message = "", AssertionOptions? options = null) => actual.IsEqualTo((HttpStatusCode)208, message, options);
    /// <summary>Asserts HTTP 226 IM Used.</summary>
    public static HttpStatusCode IsIMUsed(this HttpStatusCode actual, [CallerArgumentExpression(nameof(actual))] string message = "", AssertionOptions? options = null) => actual.IsEqualTo((HttpStatusCode)226, message, options);
    /// <summary>Asserts HTTP 300 Multiple Choices.</summary>
    public static HttpStatusCode IsMultipleChoices(this HttpStatusCode actual, [CallerArgumentExpression(nameof(actual))] string message = "", AssertionOptions? options = null) => actual.IsEqualTo((HttpStatusCode)300, message, options);
    /// <summary>Asserts HTTP 301 Moved Permanently.</summary>
    public static HttpStatusCode IsMovedPermanently(this HttpStatusCode actual, [CallerArgumentExpression(nameof(actual))] string message = "", AssertionOptions? options = null) => actual.IsEqualTo((HttpStatusCode)301, message, options);
    /// <summary>Asserts HTTP 302 Found.</summary>
    public static HttpStatusCode IsFound(this HttpStatusCode actual, [CallerArgumentExpression(nameof(actual))] string message = "", AssertionOptions? options = null) => actual.IsEqualTo((HttpStatusCode)302, message, options);
    /// <summary>Asserts HTTP 303 See Other.</summary>
    public static HttpStatusCode IsSeeOther(this HttpStatusCode actual, [CallerArgumentExpression(nameof(actual))] string message = "", AssertionOptions? options = null) => actual.IsEqualTo((HttpStatusCode)303, message, options);
    /// <summary>Asserts HTTP 304 Not Modified.</summary>
    public static HttpStatusCode IsNotModified(this HttpStatusCode actual, [CallerArgumentExpression(nameof(actual))] string message = "", AssertionOptions? options = null) => actual.IsEqualTo((HttpStatusCode)304, message, options);
    /// <summary>Asserts HTTP 305 Use Proxy.</summary>
    public static HttpStatusCode IsUseProxy(this HttpStatusCode actual, [CallerArgumentExpression(nameof(actual))] string message = "", AssertionOptions? options = null) => actual.IsEqualTo((HttpStatusCode)305, message, options);
    /// <summary>Asserts HTTP 306, a reserved unused status.</summary>
    public static HttpStatusCode IsUnused(this HttpStatusCode actual, [CallerArgumentExpression(nameof(actual))] string message = "", AssertionOptions? options = null) => actual.IsEqualTo((HttpStatusCode)306, message, options);
    /// <summary>Asserts HTTP 307 Temporary Redirect.</summary>
    public static HttpStatusCode IsTemporaryRedirect(this HttpStatusCode actual, [CallerArgumentExpression(nameof(actual))] string message = "", AssertionOptions? options = null) => actual.IsEqualTo((HttpStatusCode)307, message, options);
    /// <summary>Asserts HTTP 308 Permanent Redirect.</summary>
    public static HttpStatusCode IsPermanentRedirect(this HttpStatusCode actual, [CallerArgumentExpression(nameof(actual))] string message = "", AssertionOptions? options = null) => actual.IsEqualTo((HttpStatusCode)308, message, options);
    /// <summary>Asserts HTTP 400 Bad Request.</summary>
    public static HttpStatusCode IsBadRequest(this HttpStatusCode actual, [CallerArgumentExpression(nameof(actual))] string message = "", AssertionOptions? options = null) => actual.IsEqualTo((HttpStatusCode)400, message, options);
    /// <summary>Asserts HTTP 401 Unauthorized.</summary>
    public static HttpStatusCode IsUnauthorized(this HttpStatusCode actual, [CallerArgumentExpression(nameof(actual))] string message = "", AssertionOptions? options = null) => actual.IsEqualTo((HttpStatusCode)401, message, options);
    /// <summary>Asserts HTTP 402 Payment Required.</summary>
    public static HttpStatusCode IsPaymentRequired(this HttpStatusCode actual, [CallerArgumentExpression(nameof(actual))] string message = "", AssertionOptions? options = null) => actual.IsEqualTo((HttpStatusCode)402, message, options);
    /// <summary>Asserts HTTP 403 Forbidden.</summary>
    public static HttpStatusCode IsForbidden(this HttpStatusCode actual, [CallerArgumentExpression(nameof(actual))] string message = "", AssertionOptions? options = null) => actual.IsEqualTo((HttpStatusCode)403, message, options);
    /// <summary>Asserts HTTP 404 Not Found.</summary>
    public static HttpStatusCode IsNotFound(this HttpStatusCode actual, [CallerArgumentExpression(nameof(actual))] string message = "", AssertionOptions? options = null) => actual.IsEqualTo((HttpStatusCode)404, message, options);
    /// <summary>Asserts HTTP 405 Method Not Allowed.</summary>
    public static HttpStatusCode IsMethodNotAllowed(this HttpStatusCode actual, [CallerArgumentExpression(nameof(actual))] string message = "", AssertionOptions? options = null) => actual.IsEqualTo((HttpStatusCode)405, message, options);
    /// <summary>Asserts HTTP 406 Not Acceptable.</summary>
    public static HttpStatusCode IsNotAcceptable(this HttpStatusCode actual, [CallerArgumentExpression(nameof(actual))] string message = "", AssertionOptions? options = null) => actual.IsEqualTo((HttpStatusCode)406, message, options);
    /// <summary>Asserts HTTP 407 Proxy Authentication Required.</summary>
    public static HttpStatusCode IsProxyAuthenticationRequired(this HttpStatusCode actual, [CallerArgumentExpression(nameof(actual))] string message = "", AssertionOptions? options = null) => actual.IsEqualTo((HttpStatusCode)407, message, options);
    /// <summary>Asserts HTTP 408 Request Timeout.</summary>
    public static HttpStatusCode IsRequestTimeout(this HttpStatusCode actual, [CallerArgumentExpression(nameof(actual))] string message = "", AssertionOptions? options = null) => actual.IsEqualTo((HttpStatusCode)408, message, options);
    /// <summary>Asserts HTTP 409 Conflict.</summary>
    public static HttpStatusCode IsConflict(this HttpStatusCode actual, [CallerArgumentExpression(nameof(actual))] string message = "", AssertionOptions? options = null) => actual.IsEqualTo((HttpStatusCode)409, message, options);
    /// <summary>Asserts HTTP 410 Gone.</summary>
    public static HttpStatusCode IsGone(this HttpStatusCode actual, [CallerArgumentExpression(nameof(actual))] string message = "", AssertionOptions? options = null) => actual.IsEqualTo((HttpStatusCode)410, message, options);
    /// <summary>Asserts HTTP 411 Length Required.</summary>
    public static HttpStatusCode IsLengthRequired(this HttpStatusCode actual, [CallerArgumentExpression(nameof(actual))] string message = "", AssertionOptions? options = null) => actual.IsEqualTo((HttpStatusCode)411, message, options);
    /// <summary>Asserts HTTP 412 Precondition Failed.</summary>
    public static HttpStatusCode IsPreconditionFailed(this HttpStatusCode actual, [CallerArgumentExpression(nameof(actual))] string message = "", AssertionOptions? options = null) => actual.IsEqualTo((HttpStatusCode)412, message, options);
    /// <summary>Asserts HTTP 413 Content Too Large.</summary>
    public static HttpStatusCode IsContentTooLarge(this HttpStatusCode actual, [CallerArgumentExpression(nameof(actual))] string message = "", AssertionOptions? options = null) => actual.IsEqualTo((HttpStatusCode)413, message, options);
    /// <summary>Asserts HTTP 414 URI Too Long.</summary>
    public static HttpStatusCode IsUriTooLong(this HttpStatusCode actual, [CallerArgumentExpression(nameof(actual))] string message = "", AssertionOptions? options = null) => actual.IsEqualTo((HttpStatusCode)414, message, options);
    /// <summary>Asserts HTTP 415 Unsupported Media Type.</summary>
    public static HttpStatusCode IsUnsupportedMediaType(this HttpStatusCode actual, [CallerArgumentExpression(nameof(actual))] string message = "", AssertionOptions? options = null) => actual.IsEqualTo((HttpStatusCode)415, message, options);
    /// <summary>Asserts HTTP 416 Range Not Satisfiable.</summary>
    public static HttpStatusCode IsRangeNotSatisfiable(this HttpStatusCode actual, [CallerArgumentExpression(nameof(actual))] string message = "", AssertionOptions? options = null) => actual.IsEqualTo((HttpStatusCode)416, message, options);
    /// <summary>Asserts HTTP 417 Expectation Failed.</summary>
    public static HttpStatusCode IsExpectationFailed(this HttpStatusCode actual, [CallerArgumentExpression(nameof(actual))] string message = "", AssertionOptions? options = null) => actual.IsEqualTo((HttpStatusCode)417, message, options);
    /// <summary>Asserts HTTP 418, conventionally known as I'm a Teapot and reserved as unused.</summary>
    public static HttpStatusCode IsImATeapot(this HttpStatusCode actual, [CallerArgumentExpression(nameof(actual))] string message = "", AssertionOptions? options = null) => actual.IsEqualTo((HttpStatusCode)418, message, options);
    /// <summary>Asserts HTTP 421 Misdirected Request.</summary>
    public static HttpStatusCode IsMisdirectedRequest(this HttpStatusCode actual, [CallerArgumentExpression(nameof(actual))] string message = "", AssertionOptions? options = null) => actual.IsEqualTo((HttpStatusCode)421, message, options);
    /// <summary>Asserts HTTP 422 Unprocessable Content.</summary>
    public static HttpStatusCode IsUnprocessableContent(this HttpStatusCode actual, [CallerArgumentExpression(nameof(actual))] string message = "", AssertionOptions? options = null) => actual.IsEqualTo((HttpStatusCode)422, message, options);
    /// <summary>Asserts HTTP 423 Locked.</summary>
    public static HttpStatusCode IsLocked(this HttpStatusCode actual, [CallerArgumentExpression(nameof(actual))] string message = "", AssertionOptions? options = null) => actual.IsEqualTo((HttpStatusCode)423, message, options);
    /// <summary>Asserts HTTP 424 Failed Dependency.</summary>
    public static HttpStatusCode IsFailedDependency(this HttpStatusCode actual, [CallerArgumentExpression(nameof(actual))] string message = "", AssertionOptions? options = null) => actual.IsEqualTo((HttpStatusCode)424, message, options);
    /// <summary>Asserts HTTP 425 Too Early.</summary>
    public static HttpStatusCode IsTooEarly(this HttpStatusCode actual, [CallerArgumentExpression(nameof(actual))] string message = "", AssertionOptions? options = null) => actual.IsEqualTo((HttpStatusCode)425, message, options);
    /// <summary>Asserts HTTP 426 Upgrade Required.</summary>
    public static HttpStatusCode IsUpgradeRequired(this HttpStatusCode actual, [CallerArgumentExpression(nameof(actual))] string message = "", AssertionOptions? options = null) => actual.IsEqualTo((HttpStatusCode)426, message, options);
    /// <summary>Asserts HTTP 428 Precondition Required.</summary>
    public static HttpStatusCode IsPreconditionRequired(this HttpStatusCode actual, [CallerArgumentExpression(nameof(actual))] string message = "", AssertionOptions? options = null) => actual.IsEqualTo((HttpStatusCode)428, message, options);
    /// <summary>Asserts HTTP 429 Too Many Requests.</summary>
    public static HttpStatusCode IsTooManyRequests(this HttpStatusCode actual, [CallerArgumentExpression(nameof(actual))] string message = "", AssertionOptions? options = null) => actual.IsEqualTo((HttpStatusCode)429, message, options);
    /// <summary>Asserts HTTP 431 Request Header Fields Too Large.</summary>
    public static HttpStatusCode IsRequestHeaderFieldsTooLarge(this HttpStatusCode actual, [CallerArgumentExpression(nameof(actual))] string message = "", AssertionOptions? options = null) => actual.IsEqualTo((HttpStatusCode)431, message, options);
    /// <summary>Asserts HTTP 451 Unavailable For Legal Reasons.</summary>
    public static HttpStatusCode IsUnavailableForLegalReasons(this HttpStatusCode actual, [CallerArgumentExpression(nameof(actual))] string message = "", AssertionOptions? options = null) => actual.IsEqualTo((HttpStatusCode)451, message, options);
    /// <summary>Asserts HTTP 500 Internal Server Error.</summary>
    public static HttpStatusCode IsInternalServerError(this HttpStatusCode actual, [CallerArgumentExpression(nameof(actual))] string message = "", AssertionOptions? options = null) => actual.IsEqualTo((HttpStatusCode)500, message, options);
    /// <summary>Asserts HTTP 501 Not Implemented.</summary>
    public static HttpStatusCode IsNotImplemented(this HttpStatusCode actual, [CallerArgumentExpression(nameof(actual))] string message = "", AssertionOptions? options = null) => actual.IsEqualTo((HttpStatusCode)501, message, options);
    /// <summary>Asserts HTTP 502 Bad Gateway.</summary>
    public static HttpStatusCode IsBadGateway(this HttpStatusCode actual, [CallerArgumentExpression(nameof(actual))] string message = "", AssertionOptions? options = null) => actual.IsEqualTo((HttpStatusCode)502, message, options);
    /// <summary>Asserts HTTP 503 Service Unavailable.</summary>
    public static HttpStatusCode IsServiceUnavailable(this HttpStatusCode actual, [CallerArgumentExpression(nameof(actual))] string message = "", AssertionOptions? options = null) => actual.IsEqualTo((HttpStatusCode)503, message, options);
    /// <summary>Asserts HTTP 504 Gateway Timeout.</summary>
    public static HttpStatusCode IsGatewayTimeout(this HttpStatusCode actual, [CallerArgumentExpression(nameof(actual))] string message = "", AssertionOptions? options = null) => actual.IsEqualTo((HttpStatusCode)504, message, options);
    /// <summary>Asserts HTTP 505 HTTP Version Not Supported.</summary>
    public static HttpStatusCode IsHttpVersionNotSupported(this HttpStatusCode actual, [CallerArgumentExpression(nameof(actual))] string message = "", AssertionOptions? options = null) => actual.IsEqualTo((HttpStatusCode)505, message, options);
    /// <summary>Asserts HTTP 506 Variant Also Negotiates.</summary>
    public static HttpStatusCode IsVariantAlsoNegotiates(this HttpStatusCode actual, [CallerArgumentExpression(nameof(actual))] string message = "", AssertionOptions? options = null) => actual.IsEqualTo((HttpStatusCode)506, message, options);
    /// <summary>Asserts HTTP 507 Insufficient Storage.</summary>
    public static HttpStatusCode IsInsufficientStorage(this HttpStatusCode actual, [CallerArgumentExpression(nameof(actual))] string message = "", AssertionOptions? options = null) => actual.IsEqualTo((HttpStatusCode)507, message, options);
    /// <summary>Asserts HTTP 508 Loop Detected.</summary>
    public static HttpStatusCode IsLoopDetected(this HttpStatusCode actual, [CallerArgumentExpression(nameof(actual))] string message = "", AssertionOptions? options = null) => actual.IsEqualTo((HttpStatusCode)508, message, options);
    /// <summary>Asserts HTTP 510 Not Extended, an obsoleted status.</summary>
    public static HttpStatusCode IsNotExtended(this HttpStatusCode actual, [CallerArgumentExpression(nameof(actual))] string message = "", AssertionOptions? options = null) => actual.IsEqualTo((HttpStatusCode)510, message, options);
    /// <summary>Asserts HTTP 511 Network Authentication Required.</summary>
    public static HttpStatusCode IsNetworkAuthenticationRequired(this HttpStatusCode actual, [CallerArgumentExpression(nameof(actual))] string message = "", AssertionOptions? options = null) => actual.IsEqualTo((HttpStatusCode)511, message, options);

    /// <summary>Asserts HTTP 300, also known as Multiple Choices.</summary>
    public static HttpStatusCode IsAmbiguous(this HttpStatusCode actual, [CallerArgumentExpression(nameof(actual))] string message = "", AssertionOptions? options = null) => actual.IsMultipleChoices(message, options);
    /// <summary>Asserts HTTP 301, also known as Moved Permanently.</summary>
    public static HttpStatusCode IsMoved(this HttpStatusCode actual, [CallerArgumentExpression(nameof(actual))] string message = "", AssertionOptions? options = null) => actual.IsMovedPermanently(message, options);
    /// <summary>Asserts HTTP 302, also known as Found.</summary>
    public static HttpStatusCode IsRedirect(this HttpStatusCode actual, [CallerArgumentExpression(nameof(actual))] string message = "", AssertionOptions? options = null) => actual.IsFound(message, options);
    /// <summary>Asserts HTTP 303, also known as See Other.</summary>
    public static HttpStatusCode IsRedirectMethod(this HttpStatusCode actual, [CallerArgumentExpression(nameof(actual))] string message = "", AssertionOptions? options = null) => actual.IsSeeOther(message, options);
    /// <summary>Asserts HTTP 307, also known as Temporary Redirect.</summary>
    public static HttpStatusCode IsRedirectKeepVerb(this HttpStatusCode actual, [CallerArgumentExpression(nameof(actual))] string message = "", AssertionOptions? options = null) => actual.IsTemporaryRedirect(message, options);
    /// <summary>Asserts HTTP 413, also known as Content Too Large.</summary>
    public static HttpStatusCode IsRequestEntityTooLarge(this HttpStatusCode actual, [CallerArgumentExpression(nameof(actual))] string message = "", AssertionOptions? options = null) => actual.IsContentTooLarge(message, options);
    /// <summary>Asserts HTTP 414, also known as URI Too Long.</summary>
    public static HttpStatusCode IsRequestUriTooLong(this HttpStatusCode actual, [CallerArgumentExpression(nameof(actual))] string message = "", AssertionOptions? options = null) => actual.IsUriTooLong(message, options);
    /// <summary>Asserts HTTP 416, also known as Range Not Satisfiable.</summary>
    public static HttpStatusCode IsRequestedRangeNotSatisfiable(this HttpStatusCode actual, [CallerArgumentExpression(nameof(actual))] string message = "", AssertionOptions? options = null) => actual.IsRangeNotSatisfiable(message, options);
    /// <summary>Asserts HTTP 422, also known as Unprocessable Content.</summary>
    public static HttpStatusCode IsUnprocessableEntity(this HttpStatusCode actual, [CallerArgumentExpression(nameof(actual))] string message = "", AssertionOptions? options = null) => actual.IsUnprocessableContent(message, options);
}
