namespace Softly.Extensions;

/// <summary>Additional named checks for explicit HTTP status assertions.</summary>
public static class StatusCodeAssertionExtensions
{
    /// <summary>Asserts an informational status in the 100-199 range.</summary>
    public static void IsInformational(this IAssertionsStatusCodes assertions, string? message = null)
    {
#if NET6_0_OR_GREATER
        ArgumentNullException.ThrowIfNull(assertions);
#else
        if (assertions is null)
        {
            throw new ArgumentNullException(nameof(assertions));
        }
#endif

        assertions.IsInRange((HttpStatusCode)100, (HttpStatusCode)199, message);
    }

    /// <summary>Asserts HTTP 100 Continue.</summary>
    public static void IsContinue(this IAssertionsStatusCodes assertions, string? message = null) => Check(assertions, 100, message);
    /// <summary>Asserts HTTP 101 Switching Protocols.</summary>
    public static void IsSwitchingProtocols(this IAssertionsStatusCodes assertions, string? message = null) => Check(assertions, 101, message);
    /// <summary>Asserts HTTP 102 Processing.</summary>
    public static void IsProcessing(this IAssertionsStatusCodes assertions, string? message = null) => Check(assertions, 102, message);
    /// <summary>Asserts HTTP 103 Early Hints.</summary>
    public static void IsEarlyHints(this IAssertionsStatusCodes assertions, string? message = null) => Check(assertions, 103, message);
    /// <summary>Asserts HTTP 104 Upload Resumption Supported, a temporary registration.</summary>
    public static void IsUploadResumptionSupported(this IAssertionsStatusCodes assertions, string? message = null) => Check(assertions, 104, message);
    /// <summary>Asserts HTTP 202 Accepted.</summary>
    public static void IsAccepted(this IAssertionsStatusCodes assertions, string? message = null) => Check(assertions, 202, message);
    /// <summary>Asserts HTTP 203 Non-Authoritative Information.</summary>
    public static void IsNonAuthoritativeInformation(this IAssertionsStatusCodes assertions, string? message = null) => Check(assertions, 203, message);
    /// <summary>Asserts HTTP 205 Reset Content.</summary>
    public static void IsResetContent(this IAssertionsStatusCodes assertions, string? message = null) => Check(assertions, 205, message);
    /// <summary>Asserts HTTP 206 Partial Content.</summary>
    public static void IsPartialContent(this IAssertionsStatusCodes assertions, string? message = null) => Check(assertions, 206, message);
    /// <summary>Asserts HTTP 207 Multi-Status.</summary>
    public static void IsMultiStatus(this IAssertionsStatusCodes assertions, string? message = null) => Check(assertions, 207, message);
    /// <summary>Asserts HTTP 208 Already Reported.</summary>
    public static void IsAlreadyReported(this IAssertionsStatusCodes assertions, string? message = null) => Check(assertions, 208, message);
    /// <summary>Asserts HTTP 226 IM Used.</summary>
    public static void IsIMUsed(this IAssertionsStatusCodes assertions, string? message = null) => Check(assertions, 226, message);
    /// <summary>Asserts HTTP 300 Multiple Choices.</summary>
    public static void IsMultipleChoices(this IAssertionsStatusCodes assertions, string? message = null) => Check(assertions, 300, message);
    /// <summary>Asserts HTTP 301 Moved Permanently.</summary>
    public static void IsMovedPermanently(this IAssertionsStatusCodes assertions, string? message = null) => Check(assertions, 301, message);
    /// <summary>Asserts HTTP 302 Found.</summary>
    public static void IsFound(this IAssertionsStatusCodes assertions, string? message = null) => Check(assertions, 302, message);
    /// <summary>Asserts HTTP 303 See Other.</summary>
    public static void IsSeeOther(this IAssertionsStatusCodes assertions, string? message = null) => Check(assertions, 303, message);
    /// <summary>Asserts HTTP 304 Not Modified.</summary>
    public static void IsNotModified(this IAssertionsStatusCodes assertions, string? message = null) => Check(assertions, 304, message);
    /// <summary>Asserts HTTP 305 Use Proxy.</summary>
    public static void IsUseProxy(this IAssertionsStatusCodes assertions, string? message = null) => Check(assertions, 305, message);
    /// <summary>Asserts HTTP 306, a reserved unused status.</summary>
    public static void IsUnused(this IAssertionsStatusCodes assertions, string? message = null) => Check(assertions, 306, message);
    /// <summary>Asserts HTTP 307 Temporary Redirect.</summary>
    public static void IsTemporaryRedirect(this IAssertionsStatusCodes assertions, string? message = null) => Check(assertions, 307, message);
    /// <summary>Asserts HTTP 308 Permanent Redirect.</summary>
    public static void IsPermanentRedirect(this IAssertionsStatusCodes assertions, string? message = null) => Check(assertions, 308, message);
    /// <summary>Asserts HTTP 402 Payment Required.</summary>
    public static void IsPaymentRequired(this IAssertionsStatusCodes assertions, string? message = null) => Check(assertions, 402, message);
    /// <summary>Asserts HTTP 405 Method Not Allowed.</summary>
    public static void IsMethodNotAllowed(this IAssertionsStatusCodes assertions, string? message = null) => Check(assertions, 405, message);
    /// <summary>Asserts HTTP 406 Not Acceptable.</summary>
    public static void IsNotAcceptable(this IAssertionsStatusCodes assertions, string? message = null) => Check(assertions, 406, message);
    /// <summary>Asserts HTTP 407 Proxy Authentication Required.</summary>
    public static void IsProxyAuthenticationRequired(this IAssertionsStatusCodes assertions, string? message = null) => Check(assertions, 407, message);
    /// <summary>Asserts HTTP 408 Request Timeout.</summary>
    public static void IsRequestTimeout(this IAssertionsStatusCodes assertions, string? message = null) => Check(assertions, 408, message);
    /// <summary>Asserts HTTP 409 Conflict.</summary>
    public static void IsConflict(this IAssertionsStatusCodes assertions, string? message = null) => Check(assertions, 409, message);
    /// <summary>Asserts HTTP 410 Gone.</summary>
    public static void IsGone(this IAssertionsStatusCodes assertions, string? message = null) => Check(assertions, 410, message);
    /// <summary>Asserts HTTP 411 Length Required.</summary>
    public static void IsLengthRequired(this IAssertionsStatusCodes assertions, string? message = null) => Check(assertions, 411, message);
    /// <summary>Asserts HTTP 412 Precondition Failed.</summary>
    public static void IsPreconditionFailed(this IAssertionsStatusCodes assertions, string? message = null) => Check(assertions, 412, message);
    /// <summary>Asserts HTTP 413 Content Too Large.</summary>
    public static void IsContentTooLarge(this IAssertionsStatusCodes assertions, string? message = null) => Check(assertions, 413, message);
    /// <summary>Asserts HTTP 414 URI Too Long.</summary>
    public static void IsUriTooLong(this IAssertionsStatusCodes assertions, string? message = null) => Check(assertions, 414, message);
    /// <summary>Asserts HTTP 415 Unsupported Media Type.</summary>
    public static void IsUnsupportedMediaType(this IAssertionsStatusCodes assertions, string? message = null) => Check(assertions, 415, message);
    /// <summary>Asserts HTTP 416 Range Not Satisfiable.</summary>
    public static void IsRangeNotSatisfiable(this IAssertionsStatusCodes assertions, string? message = null) => Check(assertions, 416, message);
    /// <summary>Asserts HTTP 417 Expectation Failed.</summary>
    public static void IsExpectationFailed(this IAssertionsStatusCodes assertions, string? message = null) => Check(assertions, 417, message);
    /// <summary>Asserts HTTP 418, conventionally known as I'm a Teapot and reserved as unused.</summary>
    public static void IsImATeapot(this IAssertionsStatusCodes assertions, string? message = null) => Check(assertions, 418, message);
    /// <summary>Asserts HTTP 421 Misdirected Request.</summary>
    public static void IsMisdirectedRequest(this IAssertionsStatusCodes assertions, string? message = null) => Check(assertions, 421, message);
    /// <summary>Asserts HTTP 422 Unprocessable Content.</summary>
    public static void IsUnprocessableContent(this IAssertionsStatusCodes assertions, string? message = null) => Check(assertions, 422, message);
    /// <summary>Asserts HTTP 423 Locked.</summary>
    public static void IsLocked(this IAssertionsStatusCodes assertions, string? message = null) => Check(assertions, 423, message);
    /// <summary>Asserts HTTP 424 Failed Dependency.</summary>
    public static void IsFailedDependency(this IAssertionsStatusCodes assertions, string? message = null) => Check(assertions, 424, message);
    /// <summary>Asserts HTTP 425 Too Early.</summary>
    public static void IsTooEarly(this IAssertionsStatusCodes assertions, string? message = null) => Check(assertions, 425, message);
    /// <summary>Asserts HTTP 426 Upgrade Required.</summary>
    public static void IsUpgradeRequired(this IAssertionsStatusCodes assertions, string? message = null) => Check(assertions, 426, message);
    /// <summary>Asserts HTTP 428 Precondition Required.</summary>
    public static void IsPreconditionRequired(this IAssertionsStatusCodes assertions, string? message = null) => Check(assertions, 428, message);
    /// <summary>Asserts HTTP 429 Too Many Requests.</summary>
    public static void IsTooManyRequests(this IAssertionsStatusCodes assertions, string? message = null) => Check(assertions, 429, message);
    /// <summary>Asserts HTTP 431 Request Header Fields Too Large.</summary>
    public static void IsRequestHeaderFieldsTooLarge(this IAssertionsStatusCodes assertions, string? message = null) => Check(assertions, 431, message);
    /// <summary>Asserts HTTP 451 Unavailable For Legal Reasons.</summary>
    public static void IsUnavailableForLegalReasons(this IAssertionsStatusCodes assertions, string? message = null) => Check(assertions, 451, message);
    /// <summary>Asserts HTTP 500 Internal Server Error.</summary>
    public static void IsInternalServerError(this IAssertionsStatusCodes assertions, string? message = null) => Check(assertions, 500, message);
    /// <summary>Asserts HTTP 501 Not Implemented.</summary>
    public static void IsNotImplemented(this IAssertionsStatusCodes assertions, string? message = null) => Check(assertions, 501, message);
    /// <summary>Asserts HTTP 502 Bad Gateway.</summary>
    public static void IsBadGateway(this IAssertionsStatusCodes assertions, string? message = null) => Check(assertions, 502, message);
    /// <summary>Asserts HTTP 503 Service Unavailable.</summary>
    public static void IsServiceUnavailable(this IAssertionsStatusCodes assertions, string? message = null) => Check(assertions, 503, message);
    /// <summary>Asserts HTTP 504 Gateway Timeout.</summary>
    public static void IsGatewayTimeout(this IAssertionsStatusCodes assertions, string? message = null) => Check(assertions, 504, message);
    /// <summary>Asserts HTTP 505 HTTP Version Not Supported.</summary>
    public static void IsHttpVersionNotSupported(this IAssertionsStatusCodes assertions, string? message = null) => Check(assertions, 505, message);
    /// <summary>Asserts HTTP 506 Variant Also Negotiates.</summary>
    public static void IsVariantAlsoNegotiates(this IAssertionsStatusCodes assertions, string? message = null) => Check(assertions, 506, message);
    /// <summary>Asserts HTTP 507 Insufficient Storage.</summary>
    public static void IsInsufficientStorage(this IAssertionsStatusCodes assertions, string? message = null) => Check(assertions, 507, message);
    /// <summary>Asserts HTTP 508 Loop Detected.</summary>
    public static void IsLoopDetected(this IAssertionsStatusCodes assertions, string? message = null) => Check(assertions, 508, message);
    /// <summary>Asserts HTTP 510 Not Extended, an obsoleted status.</summary>
    public static void IsNotExtended(this IAssertionsStatusCodes assertions, string? message = null) => Check(assertions, 510, message);
    /// <summary>Asserts HTTP 511 Network Authentication Required.</summary>
    public static void IsNetworkAuthenticationRequired(this IAssertionsStatusCodes assertions, string? message = null) => Check(assertions, 511, message);
    /// <summary>Asserts HTTP 300, also known as Multiple Choices.</summary>
    public static void IsAmbiguous(this IAssertionsStatusCodes assertions, string? message = null) => Check(assertions, 300, message);
    /// <summary>Asserts HTTP 301, also known as Moved Permanently.</summary>
    public static void IsMoved(this IAssertionsStatusCodes assertions, string? message = null) => Check(assertions, 301, message);
    /// <summary>Asserts HTTP 302, also known as Found.</summary>
    public static void IsRedirect(this IAssertionsStatusCodes assertions, string? message = null) => Check(assertions, 302, message);
    /// <summary>Asserts HTTP 303, also known as See Other.</summary>
    public static void IsRedirectMethod(this IAssertionsStatusCodes assertions, string? message = null) => Check(assertions, 303, message);
    /// <summary>Asserts HTTP 307, also known as Temporary Redirect.</summary>
    public static void IsRedirectKeepVerb(this IAssertionsStatusCodes assertions, string? message = null) => Check(assertions, 307, message);
    /// <summary>Asserts HTTP 413, also known as Content Too Large.</summary>
    public static void IsRequestEntityTooLarge(this IAssertionsStatusCodes assertions, string? message = null) => Check(assertions, 413, message);
    /// <summary>Asserts HTTP 414, also known as URI Too Long.</summary>
    public static void IsRequestUriTooLong(this IAssertionsStatusCodes assertions, string? message = null) => Check(assertions, 414, message);
    /// <summary>Asserts HTTP 416, also known as Range Not Satisfiable.</summary>
    public static void IsRequestedRangeNotSatisfiable(this IAssertionsStatusCodes assertions, string? message = null) => Check(assertions, 416, message);
    /// <summary>Asserts HTTP 422, also known as Unprocessable Content.</summary>
    public static void IsUnprocessableEntity(this IAssertionsStatusCodes assertions, string? message = null) => Check(assertions, 422, message);

    private static void Check(IAssertionsStatusCodes assertions, int expected, string? message)
    {
#if NET6_0_OR_GREATER
        ArgumentNullException.ThrowIfNull(assertions);
#else
        if (assertions is null)
        {
            throw new ArgumentNullException(nameof(assertions));
        }
#endif

        assertions.Equals((HttpStatusCode)expected, message);
    }
}
