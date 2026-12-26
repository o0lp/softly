namespace Softly.Logging;

/// <summary>
/// Formats a <see cref="BaseLog"/> as JSON so dashboards and scripts can read results without parsing text.
/// Assign an instance to <see cref="SoftlyLogFiles.Formatter"/> to use it. New properties may be added in later versions.
/// </summary>
public sealed class JsonLogFormatter : ILogFormatter
{
    /// <inheritdoc />
    public string FileExtension => ".json";

    /// <inheritdoc />
    public string Format(BaseLog log, string? testName = null)
    {
        Guard.ThrowIfNull(log);

        var entries = log.LogEntries;
        var report = new JsonObject
        {
            ["schemaVersion"] = 1,
            ["testName"] = testName,
            ["generated"] = DateTimeOffset.Now.ToString("O", CultureInfo.InvariantCulture),
            ["result"] = entries.Any(entry => entry.LogLevel == LogLevel.Fail) ? "failed" : "passed",
            ["passed"] = entries.Count(entry => entry.IsAssertion && entry.LogLevel == LogLevel.Pass),
            ["failed"] = entries.Count(entry => entry.LogLevel == LogLevel.Fail),
            ["entries"] = new JsonArray([.. entries.Select(FormatEntry)])
        };

        return report.ToJsonString(SoftlyJson.CreateOptions(NullValueHandling.Include, Formatting.Indented));
    }

    private static JsonNode FormatEntry(BaseConsoleLog entry) => new JsonObject
    {
        ["level"] = entry.LogLevel.ToString(),
        ["timestamp"] = entry.EntryDateTime == default ? null : entry.EntryDateTime.ToString("O", CultureInfo.InvariantCulture),
        ["isAssertion"] = entry.IsAssertion,
        ["number"] = entry.AssertionNumber,
        ["message"] = entry.Message,
        ["reason"] = entry.Error?.FailureReason.Trim(),
        ["details"] = string.IsNullOrEmpty(entry.AdditionalInfo) ? null : entry.AdditionalInfo.TrimEnd(),
        ["location"] = entry.SourceLocation
    };
}
