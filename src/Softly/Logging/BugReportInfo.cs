namespace Softly.Logging;

/// <summary>What a test framework knows about a failed test. All of it is optional; <see cref="BugReport"/> leaves out what is missing.</summary>
public sealed record BugReportInfo
{
    /// <summary>Gets the full name of the test, with its arguments if it has any.</summary>
    public string? TestName { get; init; }

    /// <summary>Gets the command that runs only this test, for example <c>dotnet test --filter "FullyQualifiedName=Shop.Tests.CheckoutTests.AddsTax"</c>.</summary>
    public string? TestCommand { get; init; }

    /// <summary>Gets the message of an exception or a failed check of the test framework that stopped the test.</summary>
    public string? ErrorMessage { get; init; }

    /// <summary>Gets the stack trace that belongs to <see cref="ErrorMessage"/>.</summary>
    public string? ErrorStackTrace { get; init; }
}
