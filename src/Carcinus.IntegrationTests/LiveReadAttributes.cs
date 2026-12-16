using Xunit;

namespace Carcinus.IntegrationTests;

// Deliberately opt in only after owner-authorized live deployment and review.
internal static class LiveReadPolicy
{
    internal static bool Enabled => string.Equals(Environment.GetEnvironmentVariable("CARCINUS_LIVE_READ_TESTS"), "1", StringComparison.Ordinal);
    internal const string Reason = "Live read-only checks require explicit post-deployment opt-in.";
}

public sealed class LiveReadFactAttribute : FactAttribute
{
    public LiveReadFactAttribute() { if (!LiveReadPolicy.Enabled) Skip = LiveReadPolicy.Reason; }
}

public sealed class LiveReadTheoryAttribute : TheoryAttribute
{
    public LiveReadTheoryAttribute() { if (!LiveReadPolicy.Enabled) Skip = LiveReadPolicy.Reason; }
}
