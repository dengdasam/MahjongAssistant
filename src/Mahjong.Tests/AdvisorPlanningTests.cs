using Mahjong.Core;
using Xunit;

namespace Mahjong.Tests;

/// <summary>
/// Waiting-state (13-logical) discard advice.
///
/// The drawn state (14 logical) is verified field-by-field against the original module's
/// golden vectors. The waiting state has no vectors — the original never emitted discard
/// analysis for it — and the port used to score every candidate with hand-wide metrics,
/// which are identical for all of them. The "recommendation" then fell through to the
/// lowest tile id: on a live hand it told the player to break a 44万 pair while holding
/// three isolated honours (南/发/白).
/// </summary>
public class AdvisorPlanningTests
{
    /// <summary>The live hand that triggered the fix: 4万4万 8万 4456 77条 8筒 南 发 白.</summary>
    private static readonly int[] LiveHand =
    {
        3, 3, 7,                       // 4万 4万 8万
        21, 21, 22, 23, 24, 24,        // 4条 4条 5条 6条 7条 7条
        16,                            // 8筒
        28, 32, 33,                    // 南 发 白
    };

    [Fact]
    public void WaitingHandPrefersIsolatedHonoursOverBreakingAPair()
    {
        var rows = DiscardAdvisor.Analyze(LiveHand);

        // A waiting hand cannot improve before drawing, so every plan reports the same
        // shanten — 3 via chiitoi here: three pairs (44万/44条/77条) beat the regular
        // path's 4.
        Assert.All(rows, r => Assert.Equal(3, r.Shanten));

        // The plan must throw away a useless honour, not a tile carrying a block.
        var top = rows[0];
        Assert.True(
            top.Discard is 28 or 32 or 33,
            $"expected an isolated honour first, got {top.Tile}");

        // Throwing 4万 (half of the pair) must keep strictly fewer advancing draws than
        // throwing an isolated honour — this is the discrimination the old code lacked.
        var south = rows.First(r => r.Discard == 28);
        var fourMan = rows.First(r => r.Discard == 3);
        Assert.True(south.Ukeire > fourMan.Ukeire,
            $"弃南 {south.Ukeire} vs 弃4万 {fourMan.Ukeire}: planned-discard metric is not discriminating");
    }

    [Fact]
    public void PlannedDiscardsNowScoreDifferently()
    {
        var rows = DiscardAdvisor.Analyze(LiveHand);
        var distinctUkeire = rows.Select(r => r.Ukeire).Distinct().Count();
        Assert.True(distinctUkeire > 1, "every candidate scored the same: the old hand-wide metric is back");
    }

    [Fact]
    public void TenpaiWaitingHandReportsItsWaits()
    {
        // 123万 456万 789万 12条 55条 — tenpai waiting on 3条.
        var hand = new[] { 0, 1, 2, 3, 4, 5, 6, 7, 8, 18, 19, 22, 22 };

        var rows = DiscardAdvisor.Analyze(hand);

        Assert.All(rows, r => Assert.Equal(0, r.Shanten));
        Assert.All(rows, r => Assert.Contains(r.Waits, w => w.Tile == "3条" && w.Remaining == 4));
    }

    [Fact]
    public void PlannedDiscardThatKeepsTenpaiCountedAtTenpai()
    {
        var hand = new[] { 0, 1, 2, 3, 4, 5, 6, 7, 8, 18, 19, 22, 22 };

        // Throwing 5条 keeps the pair; drawing 3条 next still leaves a tenpai hand.
        var rest = hand.ToList();
        rest.Remove(22);
        var planned = HandAnalyzer.PlannedTiles(hand, rest);

        Assert.True(planned.ContainsKey(20) && planned[20] == 4, "3条 must still count as a keep-tenpai draw");
    }

    [Fact]
    public void WaitingHandWithMeldsUsesTheSamePlanningRule()
    {
        // Ten concealed tiles + one meld: logical 13, the waiting state of a melded hand.
        var hand = new[] { 18, 19, 20, 22, 23, 16, 28, 32, 33, 33 };

        var rows = DiscardAdvisor.Analyze(hand, openMelds: 1);

        Assert.All(rows, r => Assert.True(r.Shanten >= 0));
        Assert.Equal(hand.Distinct().Count(), rows.Count);
        // All plans describe the same hand, so they share its shanten.
        Assert.Single(rows.Select(r => r.Shanten).Distinct());
    }
}
