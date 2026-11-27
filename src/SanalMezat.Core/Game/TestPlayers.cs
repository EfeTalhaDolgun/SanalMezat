namespace SanalMezat.Core.Game;

/// <summary>
/// Players created by the test tools (local tester, simulated crowd) carry this user id prefix,
/// so they can never be confused with real viewers and can be wiped before going live.
/// </summary>
public static class TestPlayers
{
    public const string Prefix = "test:";

    public static bool IsTest(string userId) => userId.StartsWith(Prefix, StringComparison.Ordinal);

    public static string IdFor(string name) => Prefix + name;
}
