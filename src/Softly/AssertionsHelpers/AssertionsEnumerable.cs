namespace Softly.AssertionsHelpers;

/// <summary>
/// Implements soft assertions over any enumerable sequence.
/// </summary>
/// <typeparam name="T">The element type.</typeparam>
public sealed class AssertionsEnumerable<T>(IEnumerable<T>? actual, BaseLog logging, bool failHard = false, AssertionOptions? assertionOptions = null) : IAssertionsEnumerable<T>
{
    private const int MaxDifferences = 10;
    private readonly IEnumerable<T>? _actual = actual;
    private readonly AssertionOptions? _assertionOptions = assertionOptions;

    /// <summary>Gets the log used to record assertion results.</summary>
    public BaseLog Logging { get; } = logging;

    /// <inheritdoc/>
    public void IsNull(string? message = null)
    {
        var items = _actual?.ToArray();
        Record(items is null, message, "Sequence was expected to be null.",
            FormatDetails("IsNull", "<null>", FormatSequence(items)));
    }

    /// <inheritdoc/>
    public void IsEmpty(string? message = null)
    {
        var items = _actual?.ToArray();
        Record(items is { Length: 0 }, message, "Sequence was expected to be empty.",
            FormatDetails("IsEmpty", "[]", FormatSequence(items)));
    }

    /// <inheritdoc/>
    public void IsNotEmpty(string? message = null)
    {
        var items = _actual?.ToArray();
        Record(items is { Length: > 0 }, message, "Sequence was expected to contain at least one element.",
            FormatDetails("IsNotEmpty", "at least one element", FormatSequence(items)));
    }

    /// <inheritdoc/>
    public void HasCount(int expectedCount, string? message = null)
    {
        Guard.ThrowIfNegative(expectedCount);
        var actualItems = _actual?.ToArray();
        Record(actualItems is not null && actualItems.Length == expectedCount, message,
            $"Expected sequence count {expectedCount}, but was {(actualItems is null ? "null" : actualItems.Length)}.",
            FormatDetails("HasCount", expectedCount.ToString(CultureInfo.InvariantCulture), actualItems?.Length.ToString(CultureInfo.InvariantCulture) ?? "<null>"));
    }

    /// <inheritdoc/>
    public void Contains(T expected, string? message = null, IEqualityComparer<T>? comparer = null)
    {
        var items = _actual?.ToArray();
        var matches = items is not null && items.Contains(expected, comparer ?? EqualityComparer<T>.Default);
        Record(matches, message, $"Sequence was expected to contain '{expected}'.",
            FormatDetails("Contains", $"contains '{expected}'", FormatSequence(items)));
    }

    /// <inheritdoc/>
    public void DoesNotContain(T expected, string? message = null, IEqualityComparer<T>? comparer = null)
    {
        var items = _actual?.ToArray();
        var matches = items is not null && !items.Contains(expected, comparer ?? EqualityComparer<T>.Default);
        Record(matches, message, $"Sequence was not expected to contain '{expected}'.",
            FormatDetails("DoesNotContain", $"does not contain '{expected}'", FormatSequence(items)));
    }

    /// <inheritdoc/>
    public void Equals(IEnumerable<T> expected, string? message = null, bool ignoreOrder = false, IEqualityComparer<T>? comparer = null)
    {
        Guard.ThrowIfNull(expected);
        var actualItems = _actual?.ToArray();
        var expectedItems = expected.ToArray();
        var equalityComparer = comparer ?? EqualityComparer<T>.Default;
        var matches = actualItems is not null && (ignoreOrder
            ? HaveSameElements(actualItems, expectedItems, equalityComparer)
            : actualItems.SequenceEqual(expectedItems, equalityComparer));
        var details = new StringBuilder()
            .AppendLine("Assertion: Sequence equality")
            .AppendLine(CultureInfo.InvariantCulture, $"Order-sensitive: {!ignoreOrder}")
            .AppendLine(CultureInfo.InvariantCulture, $"Expected: {FormatSequence(expectedItems)}")
            .AppendLine(CultureInfo.InvariantCulture, $"Actual: {FormatSequence(actualItems)}");
        if (!matches && actualItems is not null)
        {
            AppendDifferences(details, actualItems, expectedItems, ignoreOrder, equalityComparer);
        }

        Record(matches, message, "Sequences were not equal.", details.ToString());
    }

    /// <inheritdoc/>
    public void AllSatisfy(Func<T, bool> predicate, string? message = null)
    {
        Guard.ThrowIfNull(predicate);
        var items = _actual?.ToArray();
        Record(items is not null && items.All(predicate), message, "Not every sequence element satisfied the predicate.",
            FormatDetails("AllSatisfy", "every element satisfies the predicate", FormatSequence(items)));
    }

    /// <inheritdoc/>
    public void AnySatisfy(Func<T, bool> predicate, string? message = null)
    {
        Guard.ThrowIfNull(predicate);
        var items = _actual?.ToArray();
        Record(items is not null && items.Any(predicate), message, "No sequence element satisfied the predicate.",
            FormatDetails("AnySatisfy", "at least one element satisfies the predicate", FormatSequence(items)));
    }

    /// <inheritdoc/>
    public void IsNotNull(string? message = null)
    {
        var items = _actual?.ToArray();
        Record(items is not null, message, "Sequence was expected not to be null.",
            FormatDetails("IsNotNull", "not null", FormatSequence(items)));
    }

    /// <inheritdoc/>
    public void ContainsAll(IEnumerable<T> expected, string? message = null, IEqualityComparer<T>? comparer = null)
    {
        Guard.ThrowIfNull(expected);
        var equalityComparer = comparer ?? EqualityComparer<T>.Default;
        var actualItems = _actual?.ToArray();
        var expectedItems = expected.ToArray();
        var missing = actualItems is null ? expectedItems : expectedItems.Where(item => !actualItems.Contains(item, equalityComparer)).ToArray();
        Record(actualItems is not null && missing.Length == 0, message, $"Sequence was missing {missing.Length} expected element(s): {FormatSequence(missing)}.",
            FormatDetails("ContainsAll", $"contains all of {FormatSequence(expectedItems)}", FormatSequence(actualItems)));
    }

    /// <inheritdoc/>
    public void HasNoDuplicates(string? message = null, IEqualityComparer<T>? comparer = null)
    {
        var items = _actual?.ToArray();
        var seen = new HashSet<T>(comparer ?? EqualityComparer<T>.Default);
        var duplicates = items is null ? [] : items.Where(item => !seen.Add(item)).ToArray();
        Record(items is not null && duplicates.Length == 0, message, $"Sequence contained duplicate element(s): {FormatSequence(duplicates)}.",
            FormatDetails("HasNoDuplicates", "no duplicate elements", FormatSequence(items)));
    }

    /// <inheritdoc/>
    public void IsInOrder(string? message = null, IComparer<T>? comparer = null)
    {
        var items = _actual?.ToArray();
        Record(IsSorted(items, comparer, 1), message, "Sequence was not sorted in ascending order.",
            FormatDetails("IsInOrder", "ascending order", FormatSequence(items)));
    }

    /// <inheritdoc/>
    public void IsInDescendingOrder(string? message = null, IComparer<T>? comparer = null)
    {
        var items = _actual?.ToArray();
        Record(IsSorted(items, comparer, -1), message, "Sequence was not sorted in descending order.",
            FormatDetails("IsInDescendingOrder", "descending order", FormatSequence(items)));
    }

    /// <inheritdoc/>
    public void NoneSatisfy(Func<T, bool> predicate, string? message = null)
    {
        Guard.ThrowIfNull(predicate);
        var items = _actual?.ToArray();
        Record(items is not null && !items.Any(predicate), message, "At least one sequence element satisfied the predicate.",
            FormatDetails("NoneSatisfy", "no element satisfies the predicate", FormatSequence(items)));
    }

    private static void AppendDifferences(StringBuilder details, T[] actual, T[] expected, bool ignoreOrder, IEqualityComparer<T> comparer)
    {
        details.AppendLine("Differences:");
        var differences = ignoreOrder ? DescribeUnmatched(actual, expected, comparer) : DescribePositions(actual, expected, comparer);
        var count = 0;
        foreach (var difference in differences)
        {
            if (++count > MaxDifferences)
            {
                details.AppendLine("... more differences not shown");
                return;
            }

            details.AppendLine(difference);
        }
    }

    private static IEnumerable<string> DescribePositions(T[] actual, T[] expected, IEqualityComparer<T> comparer)
    {
        for (var index = 0; index < Math.Max(actual.Length, expected.Length); index++)
        {
            if (index >= actual.Length)
            {
                yield return $"[{index}]: expected {ValueFormatter.FormatDetailed(expected[index])}, actual <missing>";
            } else if (index >= expected.Length)
            {
                yield return $"[{index}]: expected <missing>, actual {ValueFormatter.FormatDetailed(actual[index])}";
            } else if (!comparer.Equals(actual[index], expected[index]))
            {
                yield return $"[{index}]: expected {ValueFormatter.FormatDetailed(expected[index])}, actual {ValueFormatter.FormatDetailed(actual[index])}";
            }
        }
    }

    private static IEnumerable<string> DescribeUnmatched(T[] actual, T[] expected, IEqualityComparer<T> comparer)
    {
        var missing = new List<T>(expected);
        var unexpected = new List<T>();
        foreach (var item in actual)
        {
            var index = missing.FindIndex(candidate => comparer.Equals(item, candidate));
            if (index < 0)
            {
                unexpected.Add(item);
            } else
            {
                missing.RemoveAt(index);
            }
        }

        return missing.Select(item => $"missing {ValueFormatter.FormatDetailed(item)}")
            .Concat(unexpected.Select(item => $"unexpected {ValueFormatter.FormatDetailed(item)}"));
    }

    private static bool IsSorted(T[]? items, IComparer<T>? comparer, int direction)
    {
        if (items is null)
        {
            return false;
        }

        var itemComparer = comparer ?? Comparer<T>.Default;
        for (var index = 1; index < items.Length; index++)
        {
            if (itemComparer.Compare(items[index - 1], items[index]) * direction > 0)
            {
                return false;
            }
        }

        return true;
    }

    private static bool HaveSameElements(T[] actual, T[] expected, IEqualityComparer<T> comparer)
    {
        if (actual.Length != expected.Length)
        {
            return false;
        }

        var unmatched = new List<T>(expected);
        foreach (var item in actual)
        {
            var matchIndex = unmatched.FindIndex(candidate => comparer.Equals(item, candidate));
            if (matchIndex < 0)
            {
                return false;
            }

            unmatched.RemoveAt(matchIndex);
        }

        return unmatched.Count == 0;
    }

    private void Record(bool passed, string? message, string failureReason, string? assertionDetails = null)
    {
        if (passed)
        {
            Logging.Pass(message, failureReason, true, assertionDetails, _assertionOptions);
        } else
        {
            Logging.Fail(message, new ErrorMessage(failureReason), true, failHard, assertionDetails, _assertionOptions);
        }
    }

    private static string FormatSequence(T[]? items)
    {
        if (items is null)
        {
            return "<null>";
        }

        var output = new StringBuilder().Append('[');
        for (var index = 0; index < items.Length; index++)
        {
            if (index > 0)
            {
                output.Append(", ");
            }

            output.Append(AssertionRecorder.Format(items[index]));
        }

        return output.Append(']').ToString();
    }

    private static string FormatDetails(string assertion, string expected, string actual) => new StringBuilder()
        .AppendLine(CultureInfo.InvariantCulture, $"Assertion: {assertion}")
        .AppendLine(CultureInfo.InvariantCulture, $"Expected: {expected}")
        .AppendLine(CultureInfo.InvariantCulture, $"Actual: {actual}")
        .ToString();
}
