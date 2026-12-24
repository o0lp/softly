namespace Softly.MSTest;

/// <summary>
/// Provides opt-in per-test Softly logging and fails the MSTest when soft assertions fail.
/// </summary>
[Obsolete("SoftlyMSTestTest is obsolete. Inherit from SoftlyMSTest instead.", false)]
[TestClass]
public abstract class SoftlyMSTestTest : SoftlyMSTest
{
}
