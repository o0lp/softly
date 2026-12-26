namespace Softly.Logging;

internal static class LogSanitizer
{
    private const string SensitiveNames = "password|passwd|pwd|pw|client[_-]?secret|secret|token|access[_-]?token|refresh[_-]?token|id[_-]?token|(?:x-)?api[_-]?key";
    private const RegexOptions Flags = RegexOptions.IgnoreCase | RegexOptions.CultureInvariant;
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(5);

    private static readonly Regex QueryParameters = new($"(?<=[?&;]\\s?|^|\\bActual: |\\bExpected: |')((?:{SensitiveNames})=)[^&\\s\"';]*", Flags, Timeout);
    private static readonly Regex JsonProperties = new($"(\"(?:{SensitiveNames}|(?:proxy-)?authorization)\"\\s*:\\s*)(?:\"(?:[^\"\\\\]|\\\\.)*\"|-?[0-9][0-9.eE+-]*)", Flags, Timeout);

    // JSON that is itself inside a JSON string, such as a serialized request body.
    private static readonly Regex EscapedJsonProperties = new($"(\\\\\"(?:{SensitiveNames}|(?:proxy-)?authorization)\\\\\"\\s*:\\s*\\\\\")[^\"\\\\]*", Flags, Timeout);
    private static readonly Regex AuthorizationHeaders = new("(\\b(?:proxy-)?authorization\\s*[:=]\\s*(?:basic|bearer|digest|negotiate)\\s+)[^\\r\\n'\"]+", Flags, Timeout);

    // Requires a digit so that prose such as "bearer authentication" is left readable.
    private static readonly Regex BearerTokens = new("(\\bbearer\\s+)(?=[a-z._~+/-]*[0-9])[a-z0-9._~+/-]{8,}=*", Flags, Timeout);

    public const string Mask = "***";

    public static string? Apply(string? text, AssertionOptions options, Action<string>? warning = null)
    {
        if (string.IsNullOrEmpty(text))
        {
            return text;
        }

        if (options.RedactSensitiveValues)
        {
            try
            {
                text = QueryParameters.Replace(text, $"$1{Mask}");
                text = JsonProperties.Replace(text, $"$1\"{Mask}\"");
                text = EscapedJsonProperties.Replace(text, $"$1{Mask}");
                text = AuthorizationHeaders.Replace(text, $"$1{Mask}");
                text = BearerTokens.Replace(text, $"$1{Mask}");
            } catch (RegexMatchTimeoutException)
            {
                // Never leak unredacted values, and never let logging crash the assertion.
                text = Mask;
            }
        }

        if (options.Redact is not null)
        {
            try
            {
                text = options.Redact(text!);
                if (text is null)
                {
                    warning?.Invoke("Custom log redaction returned null; affected text was masked.");
                    text = Mask;
                }
            } catch (Exception exception)
            {
                warning?.Invoke($"Custom log redaction failed ({exception.GetType().Name}); affected text was masked.");
                text = Mask;
            }
        }

        if (options.MaxDetailLength is { } max && text!.Length > max)
        {
            text = $"{text.Substring(0, max)}... [truncated {text.Length - max} characters]";
        }

        return text;
    }
}
