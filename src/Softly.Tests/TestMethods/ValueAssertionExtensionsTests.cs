using System.Net;

namespace Softly.Tests.TestMethods;

[TestClass]
[TestCategory(TestTrait.Unit)]
public sealed class ValueAssertionExtensionsTests
{
    private static readonly DateTime Noon = new(2026, 1, 2, 12, 0, 0, DateTimeKind.Utc);
    private static readonly Uri Page = new("https://example.test/orders?id=5");
    private static readonly Dictionary<string, int> Stock = new() { ["apple"] = 3 };

    private static HttpResponseMessage Response()
    {
        var response = new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("{\"id\":1}", System.Text.Encoding.UTF8, "application/json") };
        response.Headers.Add("X-Trace", "abc");
        return response;
    }

    [TestMethod]
    public async Task PassingAssertionsReturnTheOriginalValue()
    {
        using var scope = TestLogs.BeginScope();
        using var response = Response();
        var id = Guid.NewGuid();
        var numbers = new[] { 1, 2, 3 };

        Assert.AreEqual("abc", "abc".HasLength(3).DoesNotMatch("^x"));
        Assert.IsNull(((string?)null).DoesNotMatch("x"));
        Assert.AreSame(numbers, numbers.ContainsAll([3, 1])!.HasNoDuplicates()!.IsInOrder()!.NoneSatisfy(number => number > 3));
        new[] { 3, 2, 1 }.IsInDescendingOrder();
        Assert.AreEqual(2, 2.IsOneOf([1, 2]));
        "b".IsOneOf(["a", "b"]);
        Assert.AreSame(Stock, Stock.HasKey("apple")!.DoesNotHaveKey("pear")!.HasEntry("apple", 3));
        Assert.AreEqual(Noon, Noon.IsOnOrBefore(Noon).IsOnOrAfter(Noon).IsOnOrBefore(Noon.AddTicks(1)));
        new DateTimeOffset(Noon).IsOnOrBefore(new DateTimeOffset(Noon)).IsOnOrAfter(new DateTimeOffset(Noon).AddTicks(-1));
        TimeSpan.FromSeconds(2).IsGreaterThan(TimeSpan.FromSeconds(1)).IsLessThan(TimeSpan.FromSeconds(3))
            .IsCloseTo(TimeSpan.FromSeconds(2.1), TimeSpan.FromSeconds(0.2)).IsInRange(TimeSpan.Zero, TimeSpan.FromSeconds(2));
        Assert.AreEqual(id, id.IsNotEmpty());
        Guid.Empty.IsEmpty();
        Assert.AreSame(Page, Page.HasScheme("https")!.HasHost("example.test")!.HasPath("/orders")!.HasQueryParameter("id")!.HasQueryParameterValue("id", "5"));
        Assert.AreSame(response, response.HasStatus(HttpStatusCode.OK)!.IsSuccess()!.HasHeader("X-Trace")!.HasHeaderValue("X-Trace", "abc")!.HasContentType("application/json"));
        await response.ContentContainsAsync("\"id\"");
        new { Id = 1, Name = "a" }.IsEquivalentToIgnoring(new { Id = 2, Name = "a" }, ["id"]);

        Assert.AreEqual(0, scope.Log.FailCount, scope.Log.ToReport());
    }

    [TestMethod]
    public async Task EveryFailureIsRecordedWithTheSourceExpression()
    {
        using var scope = TestLogs.BeginScope();
        using var response = Response();
        var numbers = new[] { 2, 1, 2 };

        "abc".HasLength(2);
        ((string?)null).HasLength(0);
        "abc".DoesNotMatch("b");
        numbers.ContainsAll([9]);
        numbers.HasNoDuplicates();
        numbers.IsInOrder();
        numbers.IsInDescendingOrder();
        numbers.NoneSatisfy(number => number == 1);
        5.IsOneOf([1, 2]);
        Stock.HasKey("pear");
        Stock.DoesNotHaveKey("apple");
        Stock.HasEntry("apple", 4);
        Noon.IsOnOrBefore(Noon.AddTicks(-1));
        Noon.IsOnOrAfter(Noon.AddTicks(1));
        new DateTimeOffset(Noon).IsOnOrBefore(new DateTimeOffset(Noon).AddTicks(-1));
        new DateTimeOffset(Noon).IsOnOrAfter(new DateTimeOffset(Noon).AddTicks(1));
        TimeSpan.Zero.IsGreaterThan(TimeSpan.Zero);
        TimeSpan.Zero.IsLessThan(TimeSpan.Zero);
        TimeSpan.Zero.IsCloseTo(TimeSpan.FromSeconds(1), TimeSpan.Zero);
        TimeSpan.Zero.IsInRange(TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(2));
        Guid.Empty.IsNotEmpty();
        Guid.NewGuid().IsEmpty();
        Page.HasScheme("http");
        Page.HasHost("other");
        Page.HasPath("/");
        Page.HasQueryParameter("name");
        Page.HasQueryParameterValue("id", "6");
        response.HasStatus(HttpStatusCode.Created);
        ((HttpResponseMessage?)null).IsSuccess();
        response.HasHeader("Missing");
        response.HasHeaderValue("X-Trace", "x");
        response.HasContentType("text/html");
        await response.ContentContainsAsync("missing");
        new { Id = 1, Name = "a" }.IsEquivalentToIgnoring(new { Id = 2, Name = "b" }, ["id"]);

        Assert.AreEqual(34, scope.Log.AssertionFailCount);
        Assert.AreEqual(0, scope.Log.PassCount);
        Assert.AreEqual("numbers", scope.Log.LogEntries[3].Message);
    }

    [TestMethod]
    [DataRow("{\"a\":1,\"b\":[1,2]}", "{ \"b\": [1, 2], \"a\": 1 }", true)]
    [DataRow("{\"a\":1}", "{\"a\":2}", false)]
    [DataRow("[1,2]", "[2,1]", false)]
    [DataRow("{\"a\":null}", "{}", false)]
    [DataRow("<html>", "{}", false)]
    [DataRow("", "{}", false)]
    [DataRow(null, "{}", false)]
    [DataRow(null, "null", false)]
    [DataRow("null", "null", true)]
    public void JsonIsComparedByContent(string? actual, string expected, bool passes)
    {
        using var scope = TestLogs.BeginScope();

        var returned = actual.IsJsonEquivalentTo(expected);

        Assert.IsTrue(ReferenceEquals(returned, actual));
        Assert.AreEqual(passes ? 0 : 1, scope.Log.AssertionFailCount);
        Assert.AreEqual(passes ? 1 : 0, scope.Log.PassCount);
    }

    [TestMethod]
    public void JsonComparisonIgnoresMembersAndRejectsInvalidExpectedJson()
    {
        using var scope = TestLogs.BeginScope();

        "{\"id\":1,\"name\":\"a\"}".IsJsonEquivalentTo("{\"id\":2,\"name\":\"a\"}", ["ID"]);

        Assert.AreEqual(0, scope.Log.FailCount);
        Assert.ThrowsExactly<ArgumentException>(() => "{}".IsJsonEquivalentTo("{"));
    }
}
