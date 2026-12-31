using System.Net;
using System.Reflection;
using System.Text.Json;
using Softly.Extensions;
using Softly.Logging;

namespace Softly.Tests.TestMethods;

/// <summary>Runs the cases in the spec folder, which the Softly of every language must pass.</summary>
[TestClass]
public sealed class SharedSpecTests
{
    public static IEnumerable<object[]> Cases()
    {
        using var document = Read("assertions.json");
        return [.. document.RootElement.EnumerateArray().Select(item => new object[] { item.GetRawText() })];
    }

    [TestMethod]
    [DynamicData(nameof(Cases))]
    public void EveryCaseHasItsResult(string json)
    {
        using var document = JsonDocument.Parse(json);
        var item = document.RootElement;
        using var scope = TestLogs.BeginScope(TextWriter.Null);

        Run(item.GetProperty("check").GetString()!, item.GetProperty("actual"), [.. item.GetProperty("args").EnumerateArray()]);

        var expected = item.GetProperty("pass").GetBoolean();
        Assert.AreEqual(expected ? 1 : 0, scope.Log.PassCount, json);
        Assert.AreEqual(expected ? 0 : 1, scope.Log.AssertionFailCount, json);
    }

    [TestMethod]
    public void SecretsAreMaskedAndTheRestStaysReadable()
    {
        using var document = Read("redaction.json");
        var secret = document.RootElement.GetProperty("secret").GetString()!;
        foreach (var text in Strings(document.RootElement.GetProperty("masked")))
        {
            var report = ReportOf(text);
            Assert.IsFalse(report.Contains(secret, StringComparison.Ordinal), report);
            Assert.IsTrue(report.Contains("***", StringComparison.Ordinal), report);
        }

        foreach (var text in Strings(document.RootElement.GetProperty("readable")))
        {
            Assert.IsTrue(ReportOf(text).Contains(text, StringComparison.Ordinal), text);
        }

        foreach (var item in document.RootElement.GetProperty("exact").EnumerateArray())
        {
            var log = new BaseLog(output: TextWriter.Null);
            log.AddReportSection("Command", () => item.GetProperty("text").GetString()!);

            var report = BugReport.Create(log);
            Assert.Contains($"\n{item.GetProperty("result").GetString()!.ReplaceLineEndings("\n")}\n", report.ReplaceLineEndings("\n"));
        }
    }

    [TestMethod]
    public void DifferencesAreListedAndHaveNoSecrets()
    {
        using var document = Read("differences.json");
        foreach (var item in document.RootElement.EnumerateArray())
        {
            var log = new BaseLog(output: TextWriter.Null);
            var ignored = item.TryGetProperty("ignore", out var names) ? Strings(names) : [];
            Assertions.Verify((object)item.GetProperty("actual"), log).IsEquivalentTo(item.GetProperty("expected"), "value", ignored);

            var report = log.ToReport().ReplaceLineEndings("\n");
            Assert.Contains($"Differences:\n{string.Join('\n', Strings(item.GetProperty("differences")))}\n", report);
        }
    }

    /// <summary>Fails when a check is added here without deciding what the other languages do.</summary>
    [TestMethod]
    public void EveryFluentCheckIsListed()
    {
        var checks = typeof(AssertionExtensions).Assembly.GetExportedTypes()
            .Where(type => type.Namespace == "Softly.Extensions")
            .SelectMany(type => type.GetMethods(BindingFlags.Public | BindingFlags.Static))
            .Where(method => method.GetParameters().Any(HasSourceText))
            .Select(method => method.Name)
            .Distinct()
            .Order(StringComparer.Ordinal);
        using var document = Read("checks.json");

        Assert.AreEqual(string.Join('\n', checks), string.Join('\n', Strings(document.RootElement.GetProperty("csharp"))));
    }

    // Matched by name, because the .NET Standard build has its own copy of the attribute.
    private static bool HasSourceText(ParameterInfo parameter) =>
        parameter.CustomAttributes.Any(attribute => attribute.AttributeType.Name == "CallerArgumentExpressionAttribute");

    private static void Run(string check, JsonElement actual, JsonElement[] args)
    {
        decimal Number(int index) => args[index].GetDecimal();
        string Text(int index) => args[index].GetString()!;
        object?[] Values(int index) => Items(args[index])!;
        HttpStatusCode Status() => (HttpStatusCode)actual.GetInt32();
        IEnumerable<string>? Ignored() => args.Length > 1 ? Strings(args[1]) : null;

        switch (check)
        {
            case "IsEqualTo": Value(actual).IsEqualTo(Value(args[0])); break;
            case "IsNotEqualTo": Value(actual).IsNotEqualTo(Value(args[0])); break;
            case "IsTrue": actual.GetBoolean().IsTrue(); break;
            case "IsFalse": actual.GetBoolean().IsFalse(); break;
            case "IsNull": Value(actual).IsNull(); break;
            case "IsNotNull": Value(actual).IsNotNull(); break;
            case "IsOneOf": Value(actual).IsOneOf(Values(0)); break;
            case "IsGreaterThan": actual.GetDecimal().IsGreaterThan(Number(0)); break;
            case "IsGreaterThanOrEqualTo": actual.GetDecimal().IsGreaterThanOrEqualTo(Number(0)); break;
            case "IsLessThan": actual.GetDecimal().IsLessThan(Number(0)); break;
            case "IsLessThanOrEqualTo": actual.GetDecimal().IsLessThanOrEqualTo(Number(0)); break;
            case "IsInRange": actual.GetDecimal().IsInRange(Number(0), Number(1)); break;
            case "IsCloseTo": actual.GetDecimal().IsCloseTo(Number(0), Number(1)); break;
            case "ContainsText": actual.GetString().ContainsText(Text(0)); break;
            case "DoesNotContainText": actual.GetString().DoesNotContainText(Text(0)); break;
            case "StartsWithText": actual.GetString().StartsWithText(Text(0)); break;
            case "EndsWithText": actual.GetString().EndsWithText(Text(0)); break;
            case "Matches": actual.GetString().Matches(Text(0)); break;
            case "DoesNotMatch": actual.GetString().DoesNotMatch(Text(0)); break;
            case "HasCount": Items(actual).HasCount(args[0].GetInt32()); break;
            case "IsEmpty": Items(actual).IsEmpty("items"); break;
            case "IsNotEmpty": Items(actual).IsNotEmpty(); break;
            case "ContainsValue": Items(actual).ContainsValue(Value(args[0])); break;
            case "DoesNotContainValue": Items(actual).DoesNotContainValue(Value(args[0])); break;
            case "ContainsAll": Items(actual).ContainsAll(Values(0)); break;
            case "HasSameItemsAs": Items(actual).HasSameItemsAs(Values(0)); break;
            case "HasNoDuplicates": Items(actual).HasNoDuplicates(); break;
            case "IsInOrder": Items(actual).IsInOrder(); break;
            case "IsInDescendingOrder": Items(actual).IsInDescendingOrder(); break;
            case "HasKey": Map(actual).HasKey(Text(0)); break;
            case "DoesNotHaveKey": Map(actual).DoesNotHaveKey(Text(0)); break;
            case "HasEntry": Map(actual).HasEntry(Text(0), Value(args[1])); break;
            case "IsJsonEquivalentTo": actual.GetString().IsJsonEquivalentTo(Text(0), Ignored()); break;
            case "HasStatus": Status().IsEqualTo((HttpStatusCode)args[0].GetInt32()); break;
            case "IsSuccessStatus": Status().IsSuccessStatus(); break;
            case "IsClientErrorStatus": Status().IsClientErrorStatus(); break;
            case "IsServerErrorStatus": Status().IsServerErrorStatus(); break;
            case "IsOk": Status().IsOk(); break;
            case "IsCreated": Status().IsCreated(); break;
            case "IsNoContent": Status().IsNoContent(); break;
            case "IsBadRequest": Status().IsBadRequest(); break;
            case "IsUnauthorized": Status().IsUnauthorized(); break;
            case "IsForbidden": Status().IsForbidden(); break;
            case "IsNotFound": Status().IsNotFound(); break;
            default: Assert.Fail($"Add {check} to this test."); break;
        }
    }

    private static object? Value(JsonElement element) => element.ValueKind switch
    {
        JsonValueKind.Null => null,
        JsonValueKind.String => element.GetString(),
        JsonValueKind.Number => element.GetDecimal(),
        _ => throw new NotSupportedException($"A {element.ValueKind} is not used as a value yet."),
    };

    private static object?[]? Items(JsonElement element) =>
        element.ValueKind == JsonValueKind.Null ? null : [.. element.EnumerateArray().Select(Value)];

    private static Dictionary<string, object?>? Map(JsonElement element) =>
        element.ValueKind == JsonValueKind.Null ? null : element.EnumerateObject().ToDictionary(item => item.Name, item => Value(item.Value));

    private static string[] Strings(JsonElement element) => [.. element.EnumerateArray().Select(item => item.GetString()!)];

    private static string ReportOf(string text)
    {
        var log = new BaseLog(output: TextWriter.Null);
        Assertions.Verify(text, log).Equals("something else", "text");
        return log.ToReport();
    }

    internal static JsonDocument Read(string name)
    {
        for (var folder = new DirectoryInfo(AppContext.BaseDirectory); folder is not null; folder = folder.Parent)
        {
            var path = Path.Combine(folder.FullName, "spec", name);
            if (File.Exists(path))
            {
                return JsonDocument.Parse(File.ReadAllText(path));
            }
        }

        throw new FileNotFoundException($"spec/{name} was not found above {AppContext.BaseDirectory}.");
    }
}
