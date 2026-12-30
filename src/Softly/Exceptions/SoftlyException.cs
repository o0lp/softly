namespace Softly.Exceptions;

/// <summary>
/// Represents one or more soft assertion failures collected during a test.
/// </summary>
public sealed class SoftlyException : Exception
{
    internal const string Heading = "soft assertion(s) failed.";

    /// <summary>
    /// Initializes a new instance of the <see cref="SoftlyException"/> class.
    /// </summary>
    /// <param name="failures">The failed assertion log entries.</param>
    public SoftlyException(IReadOnlyCollection<BaseConsoleLog> failures)
        : base(CreateMessage(failures))
    {
        Guard.ThrowIfNull(failures);
        Failures = failures.ToArray();
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="SoftlyException"/> class with a message of its own, such as a bug report.
    /// </summary>
    /// <param name="failures">The failed assertion log entries.</param>
    /// <param name="details">The text below the number of failures.</param>
    public SoftlyException(IReadOnlyCollection<BaseConsoleLog> failures, string details)
        : base(CreateHeading(failures).AppendLine().Append(details).ToString())
    {
        Failures = failures.ToArray();
    }

    /// <summary>
    /// Gets the failed assertion entries represented by this exception.
    /// </summary>
    public IReadOnlyList<BaseConsoleLog> Failures { get; }

    private static string CreateMessage(IReadOnlyCollection<BaseConsoleLog> failures)
    {
        var message = CreateHeading(failures);

        foreach (var failure in failures)
        {
            message.AppendLine()
                .Append(BaseConsoleLog.FormatFailure(failure));
        }

        return message.ToString();
    }

    private static StringBuilder CreateHeading(IReadOnlyCollection<BaseConsoleLog> failures)
    {
        Guard.ThrowIfNull(failures);
        return new StringBuilder().AppendLine(CultureInfo.InvariantCulture, $"{failures.Count} {Heading}");
    }
}
