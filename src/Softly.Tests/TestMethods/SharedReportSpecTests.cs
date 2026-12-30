using System.Text.Json;
using System.Text.RegularExpressions;
using Softly.Extensions;
using Softly.Logging;

namespace Softly.Tests.TestMethods;

/// <summary>Writes the bug reports in the spec folder, which the Softly of every language must write in the same way.</summary>
/// <remarks>They change the variables of the process, so they do not run beside other tests.</remarks>
[TestClass]
[DoNotParallelize]
public sealed class SharedReportSpecTests
{
    private static readonly Dictionary<string, string?> Build = new()
    {
        ["GITHUB_ACTIONS"] = "true",
        ["GITHUB_SERVER_URL"] = "https://github.com",
        ["GITHUB_REPOSITORY"] = "acme/shop",
        ["GITHUB_REF_NAME"] = "main",
        ["GITHUB_HEAD_REF"] = null,
        ["GITHUB_SHA"] = "0123456",
        ["GITHUB_RUN_ID"] = "42"
    };

    [TestMethod]
    public void EveryReportIsWrittenAsDescribed()
    {
        var previous = Build.Keys.ToDictionary(name => name, Environment.GetEnvironmentVariable);
        SetVariables(Build);
        try
        {
            using var document = SharedSpecTests.Read("reports.json");
            foreach (var item in document.RootElement.EnumerateArray())
            {
                var expected = string.Join('\n', item.GetProperty("report").EnumerateArray().Select(line => line.GetString()));
                Assert.AreEqual(expected, Write(item), Text(item, "name"));
            }
        } finally
        {
            SetVariables(previous);
        }
    }

    private static string Write(JsonElement item)
    {
        using var scope = TestLogs.BeginScope(TextWriter.Null);
        foreach (var step in Items(item, "steps"))
        {
            scope.Log.Step(step.GetString()!);
        }

        if (item.TryGetProperty("sections", out var sections))
        {
            foreach (var section in sections.EnumerateObject())
            {
                var text = section.Value.GetString();
                scope.Log.AddReportSection(section.Name, () => text);
            }
        }

        foreach (var failure in Items(item, "failures"))
        {
            failure.GetProperty("actual").GetInt32().IsEqualTo(failure.GetProperty("expected").GetInt32(), Text(failure, "message")!);
        }

        var report = BugReport.Create(scope.Log, new BugReportInfo { TestName = Text(item, "test"), TestCommand = Text(item, "command"), ErrorMessage = Text(item, "error") })
            .Replace("\r", string.Empty, StringComparison.Ordinal);
        report = Regex.Replace(report, "[0-9-]{10} [0-9:]{8} UTC", "{date} UTC");
        report = Regex.Replace(report, "^Checked at .*\\.$", "Checked at {place}.", RegexOptions.Multiline);
        return Regex.Replace(report, "^(- \\*\\*(?:System|Runtime|Culture):\\*\\*) .+$", "$1 {system}", RegexOptions.Multiline);
    }

    private static void SetVariables(Dictionary<string, string?> variables)
    {
        foreach (var variable in variables)
        {
            Environment.SetEnvironmentVariable(variable.Key, variable.Value);
        }
    }

    private static JsonElement[] Items(JsonElement item, string name) => item.TryGetProperty(name, out var values) ? [.. values.EnumerateArray()] : [];

    private static string? Text(JsonElement item, string name) => item.TryGetProperty(name, out var value) ? value.GetString() : null;
}
