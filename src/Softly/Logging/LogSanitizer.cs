namespace Softly.Logging;

internal static class LogSanitizer
{
    private const string SensitiveNames = "password|passwd|pwd|pw|client[_-]?secret|secret|token|access[_-]?token|refresh[_-]?token|id[_-]?token|(?:x-)?api[_-]?key|x-auth-token";
    private const string JsonNames = "[\\w-]*(?:password|passwd|pwd|secret|token|api[_-]?key)s?|credentials?|(?:set-)?cookies?|pw|(?:proxy-)?authorization";

    // A list or an object, up to the bracket that closes it. When that is missing, because the text was cut, up to the end.
    private const string Nested = "(?>[\\[{](?>[^\\[\\]{}\"]|\"(?:[^\"\\\\]|\\\\.)*\"|(?<open>[\\[{])|(?<-open>[\\]}]))*(?(open)(?!))[\\]}])|[\\[{][\\s\\S]*$";
    private const RegexOptions Flags = RegexOptions.IgnoreCase | RegexOptions.CultureInvariant;
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(5);

    private static readonly Regex QueryParameters = new($"(?<![\\w-])((?:{SensitiveNames})=)(?:'[^'\\r\\n]+'?|\"[^\"\\r\\n]+\"?|[^&\\s\"';,)]*)", Flags, Timeout);
    private static readonly Regex JsonProperties = new($"(\"(?:{JsonNames})\"\\s*:\\s*)(?:\"(?:[^\"\\\\]|\\\\.)*\"|-?[0-9][0-9.eE+-]*|{Nested})", Flags, Timeout);

    // JSON that is itself inside a JSON string, such as a serialized request body.
    private static readonly Regex EscapedJsonProperties = new($"(\\\\\"(?:{JsonNames})\\\\\"\\s*:\\s*\\\\\")[^\"\\\\]*", Flags, Timeout);
    private static readonly Regex EscapedNestedJson = new($"(\\\\\"(?:{JsonNames})\\\\\"\\s*:\\s*)(?:\\[[^\\]]*\\]?|\\{{[^}}]*\\}}?)", Flags, Timeout);
    private static readonly Regex AuthorizationHeaders = new("(\\b(?:proxy-)?authorization\\s*[:=]\\s*(?:basic|bearer|digest|negotiate|token|api[-_]?key)\\s+)[^\\r\\n'\"]+", Flags, Timeout);

    // Anywhere in a line, because a value is often written after a label such as "Actual:". In -H 'Cookie: ...' \ of a
    // command, the quote and the backslash that end the line stay. Everything before them goes, because a value can have quotes too.
    private const string HeaderNames = "(?:(?:set-)?cookie|(?:x-)?api-key|x-auth-token)\\s*:\\s*";
    private static readonly Regex HeaderLines = new($"(([\"']){HeaderNames})(?!\\s)[^\\r\\n]*?(\\2[ \\t]*(?:\\\\[ \\t]*)?(?![^\\r\\n]))|((?<![\\w-]){HeaderNames})[^\\r\\n]+", Flags, Timeout);
    private static readonly Regex UrlCredentials = new("(?<=://)[^/\\s:@]+:[^/\\s@]+(?=@)", Flags, Timeout);

    // A line below "Differences:", such as $.user.password: expected "a", actual "b".
    private static readonly Regex Differences = new($"(\\.(?:{JsonNames})(?:[.\\[][^\\r\\n]*?)?: expected )[^\\r\\n]+", Flags, Timeout);

    // Tokens that are recognizable wherever they are: JSON web tokens and those of GitHub.
    private static readonly Regex KnownTokens = new("\\b(?:eyJ[a-z0-9_-]{8,}\\.[a-z0-9_-]{8,}\\.[a-z0-9_-]*|gh[pousr]_[a-z0-9]{20,}|github_pat_[a-z0-9_]{20,})", Flags, Timeout);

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
                text = Differences.Replace(text, $"$1{Mask}");
                text = JsonProperties.Replace(text, $"$1\"{Mask}\"");
                text = EscapedJsonProperties.Replace(text, $"$1{Mask}");
                text = EscapedNestedJson.Replace(text, $"$1\\\"{Mask}\\\"");
                text = AuthorizationHeaders.Replace(text, $"$1{Mask}");
                text = BearerTokens.Replace(text, $"$1{Mask}");
                text = HeaderLines.Replace(text, $"$1$4{Mask}$3");
                text = UrlCredentials.Replace(text, Mask);
                text = KnownTokens.Replace(text, Mask);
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
