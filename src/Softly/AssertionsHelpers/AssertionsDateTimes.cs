namespace Softly.AssertionsHelpers;

/// <summary>Provides date/time assertions using the supplied difference calculation.</summary>
/// <typeparam name="T">The date/time value type.</typeparam>
public sealed class AssertionsDateTimes<T>(T actual, BaseLog logging, Func<T, T, TimeSpan> difference, bool failHard = false, AssertionOptions? assertionOptions = null) : IAssertionsDateTimes<T>
    where T : struct, IComparable<T>
{
    private readonly AssertionOptions? _assertionOptions = assertionOptions;
    /// <summary>Gets the actual value.</summary>
    public T Actual { get; } = actual;

    /// <summary>Gets the log used to record assertion results.</summary>
    public BaseLog Logging { get; } = logging;

    /// <inheritdoc/>
    public void Equals(T expected, string? message = null) => Record(Actual.CompareTo(expected) == 0, message, $"Expected '{ValueFormatter.Format(expected)}', actual '{ValueFormatter.Format(Actual)}'.", "Equals", expected, Actual);

    /// <inheritdoc/>
    public void IsBefore(T expected, string? message = null) => Record(Actual.CompareTo(expected) < 0, message, $"Expected '{ValueFormatter.Format(Actual)}' to be before '{ValueFormatter.Format(expected)}'.", "IsBefore", $"before {ValueFormatter.Format(expected)}", Actual);

    /// <inheritdoc/>
    public void IsAfter(T expected, string? message = null) => Record(Actual.CompareTo(expected) > 0, message, $"Expected '{ValueFormatter.Format(Actual)}' to be after '{ValueFormatter.Format(expected)}'.", "IsAfter", $"after {ValueFormatter.Format(expected)}", Actual);

    /// <inheritdoc/>
    public void IsWithin(T expected, TimeSpan tolerance, string? message = null)
    {
        if (tolerance < TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(tolerance), "Tolerance cannot be negative.");
        }

        Record(difference(Actual, expected).Duration() <= tolerance, message,
            $"Expected '{ValueFormatter.Format(Actual)}' to be within '{ValueFormatter.Format(tolerance)}' of '{ValueFormatter.Format(expected)}'.", "IsWithin", $"{ValueFormatter.Format(expected)} ± {ValueFormatter.Format(tolerance)}", Actual);
    }

    private void Record(bool passed, string? message, string failureReason, string assertion, object expected, object actual)
    {
        var details = new StringBuilder()
            .AppendLine(CultureInfo.InvariantCulture, $"Assertion: {assertion}")
            .AppendLine(CultureInfo.InvariantCulture, $"Expected: {ValueFormatter.Format(expected)}")
            .AppendLine(CultureInfo.InvariantCulture, $"Actual: {ValueFormatter.Format(actual)}")
            .ToString();

        if (passed)
        {
            Logging.Pass(message, failureReason, true, details, _assertionOptions);
        } else
        {
            Logging.Fail(message, new ErrorMessage(failureReason), true, failHard, details, _assertionOptions);
        }
    }
}
