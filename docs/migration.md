# Moving from other assertion libraries

Softly works next to your current assertions, so you can move one test class at a time. Inherit from the [adapter base class](framework-adapters.md), then replace assertions as you touch each test.

One behavior changes: a failed Softly assertion does not stop the test. Where later lines depend on a check, such as reading a property after a null check, keep the hard assertion, set `failHard: true` on a `Verify` factory, or group the steps with `Assertions.Soft`.

## Framework assertions

| MSTest | NUnit | xUnit | Softly |
|---|---|---|---|
| `Assert.AreEqual(e, a)` | `Assert.That(a, Is.EqualTo(e))` | `Assert.Equal(e, a)` | `a.IsEqualTo(e)` |
| `Assert.IsTrue(a)` | `Assert.That(a, Is.True)` | `Assert.True(a)` | `a.IsTrue()` |
| `Assert.IsNotNull(a)` | `Assert.That(a, Is.Not.Null)` | `Assert.NotNull(a)` | `a.IsNotNull()` |
| `StringAssert.Contains(a, e)` | `Assert.That(a, Does.Contain(e))` | `Assert.Contains(e, a)` | `a.ContainsText(e)` |
| `CollectionAssert.AreEquivalent(e, a)` | `Assert.That(a, Is.EquivalentTo(e))` | `Assert.Equivalent(e, a)` | `a.HasSameItemsAs(e)` |
| `Assert.Throws<T>(f)` | `Assert.Catch<T>(f)` | `Assert.ThrowsAny<T>(f)` | `f.Throws<T>()` where `f` is an `Action` |
| `Assert.ThrowsExactly<T>(f)` | `Assert.Throws<T>(f)` | `Assert.Throws<T>(f)` | `f.ThrowsExactly<T>()` |
| `Assert.Scope()` (experimental) | `Assert.Multiple(...)` | `Assert.Multiple(...)` | Not needed; use `Assertions.Soft(...)` to stop after a failed step |

The actual value comes first in Softly.

## FluentAssertions, AwesomeAssertions and Shouldly

| FluentAssertions and AwesomeAssertions | Shouldly | Softly |
|---|---|---|
| `a.Should().Be(e)` | `a.ShouldBe(e)` | `a.IsEqualTo(e)` |
| `a.Should().BeEquivalentTo(e)` | `a.ShouldBeEquivalentTo(e)` | `a.IsEquivalentTo(e)` |
| `a.Should().BeGreaterThan(e)` | `a.ShouldBeGreaterThan(e)` | `a.IsGreaterThan(e)` |
| `a.Should().BeApproximately(e, t)` | `a.ShouldBe(e, t)` | `a.IsCloseTo(e, t)` |
| `a.Should().StartWith(e)` | `a.ShouldStartWith(e)` | `a.StartsWithText(e)` |
| `list.Should().HaveCount(3)` | `list.Count.ShouldBe(3)` | `list.HasCount(3)` |
| `list.Should().BeEmpty()` | `list.ShouldBeEmpty()` | `list.HasCount(0)` |
| `list.Should().OnlyContain(p)` | `list.ShouldAllBe(p)` | `list.AllSatisfy(p)` |
| `map.Should().ContainKey(k)` | `map.ShouldContainKey(k)` | `map.HasKey(k)` |
| `using (new AssertionScope())` | `a.ShouldSatisfyAllConditions(...)` | Not needed |

Check two differences when you convert:

- `IsEquivalentTo` compares the serialized JSON of both objects. Array order matters, null members are ignored by default, and members that `System.Text.Json` does not serialize are not compared.
- `OnlyContain` fails for an empty collection. `AllSatisfy` passes for one, so add `HasCount` or `IsNotEmpty` when the collection must have items.

FluentAssertions 8 and later needs [a paid license for commercial use](https://www.infoq.com/news/2025/01/fluent-assertions-v8-license); version 7 and AwesomeAssertions remain under Apache 2.0. Softly is MIT licensed.
