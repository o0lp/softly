namespace Softly.AssertionsHelpers;

/// <summary>Formats values for assertion text so output is identical on every machine and close values stay distinguishable.</summary>
internal static class ValueFormatter
{
    // Fractional seconds appear only when present, so values that differ by less than a second do not look equal.
    private const string DateTimeFormat = "yyyy-MM-dd HH:mm:ss.FFFFFFFK";
    private const int MaxDetailedLength = 500;

    public static bool IsScalar(object value) => value.GetType().IsPrimitive || value is decimal or DateTime or DateTimeOffset or Guid or TimeSpan;

    public static string Format(object? value) => value switch
    {
        null => "<null>",
        DateTime dateTime => dateTime.ToString(DateTimeFormat, CultureInfo.InvariantCulture),
        DateTimeOffset dateTimeOffset => dateTimeOffset.ToString(DateTimeFormat, CultureInfo.InvariantCulture),
        IFormattable formattable => formattable.ToString(null, CultureInfo.InvariantCulture),
        _ => value.ToString() ?? string.Empty
    };

    /// <summary>Formats a value like <see cref="AssertionRecorder.Format"/>, but shows complex values as compact JSON instead of a type name.</summary>
    public static string FormatDetailed(object? value)
    {
        if (value is null or string or Enum or Uri || IsScalar(value))
        {
            return AssertionRecorder.Format(value);
        }

        try
        {
            var json = SoftlyJson.Serialize(value, NullValueHandling.Include, Formatting.None);
            return json.Length > MaxDetailedLength ? $"<{value.GetType().Name}> (too large to show)" : json;
        } catch (Exception)
        {
            return AssertionRecorder.Format(value);
        }
    }
}
