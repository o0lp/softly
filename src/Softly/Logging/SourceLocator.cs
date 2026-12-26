namespace Softly.Logging;

/// <summary>Finds the test source line that made an assertion from the call stack.</summary>
internal static class SourceLocator
{
    private const string StackTraceHiddenAttribute = "System.Diagnostics.StackTraceHiddenAttribute";

    /// <summary>Finds the first caller outside Softly that has source information. Only call this for failures.</summary>
    public static string? FindCaller() => Find(static () => new StackTrace(1, true));

    /// <summary>Finds the first frame outside Softly in the stack of a thrown exception.</summary>
    public static string? FromException(Exception exception) => Find(() => new StackTrace(exception, true));

    /// <summary>
    /// Captures the caller at the start of an asynchronous assertion, because the caller is no longer on the stack after an await.
    /// </summary>
    public static string? CaptureCaller(BaseLog log, AssertionOptions? options) =>
        (options ?? log.AssertionOptions).IncludeSourceLocation ? FindCaller() : null;

    private static string? Find(Func<StackTrace> capture)
    {
        try
        {
            foreach (var frame in capture().GetFrames() ?? [])
            {
                var file = frame?.GetFileName();
                if (string.IsNullOrEmpty(file) || frame!.GetFileLineNumber() == 0 || IsHidden(frame))
                {
                    continue;
                }

                return $"{file}:line {frame.GetFileLineNumber().ToString(CultureInfo.InvariantCulture)}";
            }
        } catch (Exception)
        {
            // A missing or unreadable symbol file must never interrupt an assertion.
        }

        return null;
    }

    private static bool IsHidden(StackFrame frame)
    {
        var method = frame.GetMethod();
        return method is not null &&
            (method.Module.Assembly == typeof(SourceLocator).Assembly || HasHiddenAttribute(method) || (method.DeclaringType is { } type && HasHiddenAttribute(type)));
    }

    // Matched by name so helper libraries that target .NET Standard can declare the attribute themselves.
    private static bool HasHiddenAttribute(System.Reflection.MemberInfo member) =>
        member.CustomAttributes.Any(attribute => attribute.AttributeType.FullName == StackTraceHiddenAttribute);
}
