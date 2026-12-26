using Softly.AssertionsHelpers;

namespace Softly.Extensions;

/// <summary>
/// Provides fluent forms of assertions for sequences, dictionaries, dates, durations, GUIDs, URIs and HTTP responses.
/// Each method returns the original value so expectations can be chained.
/// </summary>
public static class ValueAssertionExtensions
{
    /// <summary>Asserts that a string has the expected number of characters.</summary>
    public static string? HasLength(this string? actual, int expectedLength, [CallerArgumentExpression(nameof(actual))] string message = "", AssertionOptions? options = null)
    {
        Guard.ThrowIfNegative(expectedLength);
        var length = actual?.Length.ToString(CultureInfo.InvariantCulture) ?? "<null>";
        Record(actual?.Length == expectedLength, message, options, $"Expected length {expectedLength}, but was {length}.",
            "HasLength", expectedLength.ToString(CultureInfo.InvariantCulture), length);
        return actual;
    }

    /// <summary>Asserts that a string does not match a regular expression. A null string passes, as it does for <c>DoesNotContainText</c>.</summary>
    public static string? DoesNotMatch(this string? actual, string pattern, [CallerArgumentExpression(nameof(actual))] string message = "", AssertionOptions? options = null)
    {
        Guard.ThrowIfNull(pattern);
        string reason;
        bool passed;
        try
        {
            var ignoreCase = (options ?? TestLogs.Log.AssertionOptions).IgnoreCase ? RegexOptions.IgnoreCase : RegexOptions.None;
            passed = actual is null || !Regex.IsMatch(actual, pattern, ignoreCase, TimeSpan.FromSeconds(1));
            reason = $"Expected the string not to match regular expression '{pattern}'.";
        } catch (RegexMatchTimeoutException)
        {
            passed = false;
            reason = $"Matching regular expression '{pattern}' timed out after 1 second.";
        }

        Record(passed, message, options, reason, "DoesNotMatch", $"no match for '{pattern}'", actual ?? "<null>");
        return actual;
    }

    /// <summary>
    /// Asserts that a JSON string has the same content as the expected JSON, ignoring whitespace and property order.
    /// Array order and null-valued properties are significant. Text that is not valid JSON is recorded as a failure.
    /// </summary>
    /// <param name="actual">The JSON text to verify, such as a response body.</param>
    /// <param name="expected">The expected JSON text.</param>
    /// <param name="ignoreMembers">Property names to ignore at any depth, compared without case sensitivity.</param>
    /// <param name="message">A descriptive assertion message.</param>
    /// <param name="options">Options for this assertion; overrides the active log options.</param>
    /// <exception cref="ArgumentException"><paramref name="expected"/> is not valid JSON.</exception>
    public static string? IsJsonEquivalentTo(this string? actual, string expected, IEnumerable<string>? ignoreMembers = null, [CallerArgumentExpression(nameof(actual))] string message = "", AssertionOptions? options = null)
    {
        Guard.ThrowIfNull(expected);
        JsonNode? expectedNode;
        try
        {
            expectedNode = JsonNode.Parse(expected);
        } catch (JsonException exception)
        {
            throw new ArgumentException("The expected value is not valid JSON.", nameof(expected), exception);
        }

        JsonNode? actualNode;
        try
        {
            actualNode = actual is null ? null : JsonNode.Parse(actual);
        } catch (JsonException)
        {
            Record(false, message, options, "The actual value is not valid JSON.", "JSON equivalence", expected, actual!);
            return actual;
        }

        if (actual is null)
        {
            Record(false, message, options, "The actual value is null.", "JSON equivalence", expected, "<null>");
            return actual;
        }

        Assertions.Verify((object?)actualNode, options: options).IsEquivalentTo(expectedNode, message, ignoreMembers, NullValueHandling.Include);
        return actual;
    }

    /// <summary>Asserts that a value is structurally equivalent to the expected object, ignoring the named members at any depth.</summary>
    /// <param name="actual">The value to verify.</param>
    /// <param name="expected">The expected value.</param>
    /// <param name="ignoreMembers">Serialized member names to ignore, compared without case sensitivity.</param>
    /// <param name="message">A descriptive assertion message.</param>
    /// <param name="options">Options for this assertion; overrides the active log options.</param>
    public static object? IsEquivalentToIgnoring(this object? actual, object? expected, IEnumerable<string> ignoreMembers, [CallerArgumentExpression(nameof(actual))] string message = "", AssertionOptions? options = null)
    {
        Guard.ThrowIfNull(ignoreMembers);
        Assertions.Verify(actual, options: options).IsEquivalentTo(expected, message, ignoreMembers);
        return actual;
    }

    /// <summary>Asserts that a value equals one of the expected values.</summary>
    public static T IsOneOf<T>(this T actual, IEnumerable<T> expected, [CallerArgumentExpression(nameof(actual))] string message = "", AssertionOptions? options = null)
    {
        Guard.ThrowIfNull(expected);
        var candidates = expected.ToArray();
        var list = string.Join(", ", candidates.Select(candidate => AssertionRecorder.Format(candidate)));
        Record(candidates.Contains(actual), message, options, $"Expected {AssertionRecorder.Format(actual)} to be one of: {list}.",
            "IsOneOf", $"one of [{list}]", AssertionRecorder.Format(actual));
        return actual;
    }

    /// <summary>Asserts that a sequence contains every one of the expected values.</summary>
    public static IEnumerable<T>? ContainsAll<T>(this IEnumerable<T>? actual, IEnumerable<T> expected, [CallerArgumentExpression(nameof(actual))] string message = "", AssertionOptions? options = null)
    {
        Assertions.Verify(actual, options: options).ContainsAll(expected, message);
        return actual;
    }

    /// <summary>Asserts that a sequence contains no duplicate values.</summary>
    public static IEnumerable<T>? HasNoDuplicates<T>(this IEnumerable<T>? actual, [CallerArgumentExpression(nameof(actual))] string message = "", AssertionOptions? options = null)
    {
        Assertions.Verify(actual, options: options).HasNoDuplicates(message);
        return actual;
    }

    /// <summary>Asserts that a sequence is sorted in ascending order.</summary>
    public static IEnumerable<T>? IsInOrder<T>(this IEnumerable<T>? actual, [CallerArgumentExpression(nameof(actual))] string message = "", AssertionOptions? options = null)
    {
        Assertions.Verify(actual, options: options).IsInOrder(message);
        return actual;
    }

    /// <summary>Asserts that a sequence is sorted in descending order.</summary>
    public static IEnumerable<T>? IsInDescendingOrder<T>(this IEnumerable<T>? actual, [CallerArgumentExpression(nameof(actual))] string message = "", AssertionOptions? options = null)
    {
        Assertions.Verify(actual, options: options).IsInDescendingOrder(message);
        return actual;
    }

    /// <summary>Asserts that no sequence element satisfies the predicate.</summary>
    public static IEnumerable<T>? NoneSatisfy<T>(this IEnumerable<T>? actual, Func<T, bool> predicate, [CallerArgumentExpression(nameof(actual))] string message = "", AssertionOptions? options = null)
    {
        Assertions.Verify(actual, options: options).NoneSatisfy(predicate, message);
        return actual;
    }

    /// <summary>Asserts that a dictionary contains the key.</summary>
    public static IEnumerable<KeyValuePair<TKey, TValue>>? HasKey<TKey, TValue>(this IEnumerable<KeyValuePair<TKey, TValue>>? actual, TKey key, [CallerArgumentExpression(nameof(actual))] string message = "", AssertionOptions? options = null)
    {
        Assertions.VerifyDictionary(actual, options: options).ContainsKey(key, message);
        return actual;
    }

    /// <summary>Asserts that a dictionary does not contain the key.</summary>
    public static IEnumerable<KeyValuePair<TKey, TValue>>? DoesNotHaveKey<TKey, TValue>(this IEnumerable<KeyValuePair<TKey, TValue>>? actual, TKey key, [CallerArgumentExpression(nameof(actual))] string message = "", AssertionOptions? options = null)
    {
        Assertions.VerifyDictionary(actual, options: options).DoesNotContainKey(key, message);
        return actual;
    }

    /// <summary>Asserts that a dictionary maps the key to the expected value.</summary>
    public static IEnumerable<KeyValuePair<TKey, TValue>>? HasEntry<TKey, TValue>(this IEnumerable<KeyValuePair<TKey, TValue>>? actual, TKey key, TValue expected, [CallerArgumentExpression(nameof(actual))] string message = "", AssertionOptions? options = null)
    {
        Assertions.VerifyDictionary(actual, options: options).HasValue(key, expected, message);
        return actual;
    }

    /// <summary>Asserts that a date/time value is the same as or earlier than expected.</summary>
    public static DateTime IsOnOrBefore(this DateTime actual, DateTime expected, [CallerArgumentExpression(nameof(actual))] string message = "", AssertionOptions? options = null)
    {
        Record(actual <= expected, message, options, $"Expected '{ValueFormatter.Format(actual)}' to be on or before '{ValueFormatter.Format(expected)}'.",
            "IsOnOrBefore", $"on or before {ValueFormatter.Format(expected)}", ValueFormatter.Format(actual));
        return actual;
    }

    /// <summary>Asserts that a date/time value is the same as or later than expected.</summary>
    public static DateTime IsOnOrAfter(this DateTime actual, DateTime expected, [CallerArgumentExpression(nameof(actual))] string message = "", AssertionOptions? options = null)
    {
        Record(actual >= expected, message, options, $"Expected '{ValueFormatter.Format(actual)}' to be on or after '{ValueFormatter.Format(expected)}'.",
            "IsOnOrAfter", $"on or after {ValueFormatter.Format(expected)}", ValueFormatter.Format(actual));
        return actual;
    }

    /// <summary>Asserts that a date/time offset is the same as or earlier than expected.</summary>
    public static DateTimeOffset IsOnOrBefore(this DateTimeOffset actual, DateTimeOffset expected, [CallerArgumentExpression(nameof(actual))] string message = "", AssertionOptions? options = null)
    {
        Record(actual <= expected, message, options, $"Expected '{ValueFormatter.Format(actual)}' to be on or before '{ValueFormatter.Format(expected)}'.",
            "IsOnOrBefore", $"on or before {ValueFormatter.Format(expected)}", ValueFormatter.Format(actual));
        return actual;
    }

    /// <summary>Asserts that a date/time offset is the same as or later than expected.</summary>
    public static DateTimeOffset IsOnOrAfter(this DateTimeOffset actual, DateTimeOffset expected, [CallerArgumentExpression(nameof(actual))] string message = "", AssertionOptions? options = null)
    {
        Record(actual >= expected, message, options, $"Expected '{ValueFormatter.Format(actual)}' to be on or after '{ValueFormatter.Format(expected)}'.",
            "IsOnOrAfter", $"on or after {ValueFormatter.Format(expected)}", ValueFormatter.Format(actual));
        return actual;
    }

    /// <summary>Asserts that a duration is longer than expected.</summary>
    public static TimeSpan IsGreaterThan(this TimeSpan actual, TimeSpan expected, [CallerArgumentExpression(nameof(actual))] string message = "", AssertionOptions? options = null)
    {
        Assertions.Verify(actual, options: options).IsGreaterThan(expected, message);
        return actual;
    }

    /// <summary>Asserts that a duration is shorter than expected.</summary>
    public static TimeSpan IsLessThan(this TimeSpan actual, TimeSpan expected, [CallerArgumentExpression(nameof(actual))] string message = "", AssertionOptions? options = null)
    {
        Assertions.Verify(actual, options: options).IsLessThan(expected, message);
        return actual;
    }

    /// <summary>Asserts that a duration is within tolerance of expected.</summary>
    public static TimeSpan IsCloseTo(this TimeSpan actual, TimeSpan expected, TimeSpan tolerance, [CallerArgumentExpression(nameof(actual))] string message = "", AssertionOptions? options = null)
    {
        Assertions.Verify(actual, options: options).IsCloseTo(expected, tolerance, message);
        return actual;
    }

    /// <summary>Asserts that a duration is within the inclusive range.</summary>
    public static TimeSpan IsInRange(this TimeSpan actual, TimeSpan minimum, TimeSpan maximum, [CallerArgumentExpression(nameof(actual))] string message = "", AssertionOptions? options = null)
    {
        Assertions.Verify(actual, options: options).IsInRange(minimum, maximum, message);
        return actual;
    }

    /// <summary>Asserts that a GUID is <see cref="Guid.Empty"/>.</summary>
    public static Guid IsEmpty(this Guid actual, [CallerArgumentExpression(nameof(actual))] string message = "", AssertionOptions? options = null)
    {
        Assertions.Verify(actual, options: options).IsEmpty(message);
        return actual;
    }

    /// <summary>Asserts that a GUID is not <see cref="Guid.Empty"/>.</summary>
    public static Guid IsNotEmpty(this Guid actual, [CallerArgumentExpression(nameof(actual))] string message = "", AssertionOptions? options = null)
    {
        Assertions.Verify(actual, options: options).IsNotEmpty(message);
        return actual;
    }

    /// <summary>Asserts that a URI has the expected scheme.</summary>
    public static Uri? HasScheme(this Uri? actual, string expected, [CallerArgumentExpression(nameof(actual))] string message = "", AssertionOptions? options = null)
    {
        Assertions.Verify(actual, options: options).HasScheme(expected, message);
        return actual;
    }

    /// <summary>Asserts that a URI has the expected host.</summary>
    public static Uri? HasHost(this Uri? actual, string expected, [CallerArgumentExpression(nameof(actual))] string message = "", AssertionOptions? options = null)
    {
        Assertions.Verify(actual, options: options).HasHost(expected, message);
        return actual;
    }

    /// <summary>Asserts that a URI has the expected absolute path.</summary>
    public static Uri? HasPath(this Uri? actual, string expected, [CallerArgumentExpression(nameof(actual))] string message = "", AssertionOptions? options = null)
    {
        Assertions.Verify(actual, options: options).HasPath(expected, message);
        return actual;
    }

    /// <summary>Asserts that a URI has the named query parameter.</summary>
    public static Uri? HasQueryParameter(this Uri? actual, string name, [CallerArgumentExpression(nameof(actual))] string message = "", AssertionOptions? options = null)
    {
        Assertions.Verify(actual, options: options).HasQueryParameter(name, null, message);
        return actual;
    }

    /// <summary>Asserts that a URI has the named query parameter with the expected value.</summary>
    public static Uri? HasQueryParameterValue(this Uri? actual, string name, string expected, [CallerArgumentExpression(nameof(actual))] string message = "", AssertionOptions? options = null)
    {
        Assertions.Verify(actual, options: options).HasQueryParameter(name, expected, message);
        return actual;
    }

    /// <summary>Asserts that a response has the expected status code.</summary>
    public static HttpResponseMessage? HasStatus(this HttpResponseMessage? actual, HttpStatusCode expected, [CallerArgumentExpression(nameof(actual))] string message = "", AssertionOptions? options = null)
    {
        Assertions.Verify(actual, options: options).HasStatus(expected, message);
        return actual;
    }

    /// <summary>Asserts that a response has a 2xx success status.</summary>
    public static HttpResponseMessage? IsSuccess(this HttpResponseMessage? actual, [CallerArgumentExpression(nameof(actual))] string message = "", AssertionOptions? options = null)
    {
        Assertions.Verify(actual, options: options).IsSuccess(message);
        return actual;
    }

    /// <summary>Asserts that a response or its content has the named header.</summary>
    public static HttpResponseMessage? HasHeader(this HttpResponseMessage? actual, string name, [CallerArgumentExpression(nameof(actual))] string message = "", AssertionOptions? options = null)
    {
        Assertions.Verify(actual, options: options).HasHeader(name, message);
        return actual;
    }

    /// <summary>Asserts that the named header contains the expected value.</summary>
    public static HttpResponseMessage? HasHeaderValue(this HttpResponseMessage? actual, string name, string expected, [CallerArgumentExpression(nameof(actual))] string message = "", AssertionOptions? options = null)
    {
        Assertions.Verify(actual, options: options).HasHeaderValue(name, expected, message);
        return actual;
    }

    /// <summary>Asserts that a response has the expected media type, such as <c>application/json</c>.</summary>
    public static HttpResponseMessage? HasContentType(this HttpResponseMessage? actual, string mediaType, [CallerArgumentExpression(nameof(actual))] string message = "", AssertionOptions? options = null)
    {
        Assertions.Verify(actual, options: options).HasContentType(mediaType, message);
        return actual;
    }

    /// <summary>Asserts that a response body contains the expected text.</summary>
    public static Task ContentContainsAsync(this HttpResponseMessage? actual, string expected, [CallerArgumentExpression(nameof(actual))] string message = "", AssertionOptions? options = null) =>
        Assertions.Verify(actual, options: options).ContentContainsAsync(expected, message);

    private static void Record(bool passed, string message, AssertionOptions? options, string failureReason, string assertion, string expected, string actual) =>
        AssertionRecorder.Record(TestLogs.Log, false, options, passed, message, failureReason, assertion, expected, actual);
}
