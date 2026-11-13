using Mahjong.Core;
using Xunit;

namespace Mahjong.Tests;

/// <summary>Late-game hands with exposed melds have fewer concealed tiles.</summary>
public class HandShapeTests
{
    [Theory]
    [InlineData(13, 0, false)]
    [InlineData(14, 0, true)]
    [InlineData(10, 1, false)]
    [InlineData(11, 1, true)]
    [InlineData(7, 2, false)]
    [InlineData(8, 2, true)]
    [InlineData(4, 3, false)]
    [InlineData(5, 3, true)]
    [InlineData(1, 4, false)]
    [InlineData(2, 4, true)]
    public void InfersMeldsAndDrawState(int count, int melds, bool drawn)
    {
        Assert.Equal(melds, HandShape.InferOpenMelds(count));
        Assert.True(HandShape.IsPlayable(count));
        Assert.Equal(drawn, HandShape.IsDrawn(count));
        Assert.True(HandShape.IsPlayable(count, melds));
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(0)]
    [InlineData(3)]
    [InlineData(6)]
    [InlineData(9)]
    [InlineData(12)]
    [InlineData(15)]
    [InlineData(16)]
    public void RejectsCountsThatCannotComeFromMelds(int count)
    {
        Assert.Equal(-1, HandShape.InferOpenMelds(count));
        Assert.False(HandShape.IsPlayable(count));
    }

    [Fact]
    public void ForcedMeldCountRejectsAMismatchedHand()
    {
        Assert.False(HandShape.IsPlayable(10, 0));   // 门清 10 张：一定是漏检
        Assert.True(HandShape.IsPlayable(10, 1));   // 1 副露 10 张：合法残局
        Assert.False(HandShape.IsPlayable(13, 1));  // 1 副露不可能有 13 张暗牌
        Assert.False(HandShape.IsPlayable(1, 5));   // 副露数越界
    }

    [Fact]
    public void AdvisorAnalysesTenTileHandWithOneMeld()
    {
        var hand = new[] { 0, 1, 2, 3, 4, 5, 9, 10, 11, 27 };

        var rows = DiscardAdvisor.Analyze(hand, openMelds: 1);

        Assert.Equal(hand.Distinct().Count(), rows.Count);
        Assert.All(rows, row => Assert.True(row.Shanten >= 0));
    }

    [Fact]
    public void AdvisorAnalysesElevenTileDrawnHandWithOneMeld()
    {
        var hand = new[] { 0, 1, 2, 3, 4, 5, 9, 10, 11, 27, 28 };

        var rows = DiscardAdvisor.Analyze(hand, openMelds: 1);

        Assert.Equal(hand.Distinct().Count(), rows.Count);
        Assert.All(rows, row => Assert.True(row.Shanten >= 0));
    }

    [Fact]
    public void AdvisorAnalysesFourMeldEndgame()
    {
        var hand = new[] { 0, 27 };

        var rows = DiscardAdvisor.Analyze(hand, openMelds: 4);

        Assert.Equal(2, rows.Count);
    }

    [Fact]
    public void HintListsEveryLegalCount() =>
        Assert.Equal("1/2/4/5/7/8/10/11/13/14", HandShape.LegalCountsHint);

    [Theory]
    [InlineData(13, 6)]
    [InlineData(14, 6)]
    [InlineData(11, 5)]
    [InlineData(10, 5)]
    [InlineData(8, 4)]
    [InlineData(5, 3)]
    [InlineData(2, 2)]
    [InlineData(1, 2)]
    public void ShantenCeilingDropsWithEveryMeld(int handCount, int expected) =>
        Assert.Equal(expected, HandShape.MaxShanten(handCount));

    [Fact]
    public void ShantenCeilingHonoursAnExplicitMeldCount()
    {
        // The camera saw 13 tiles but the player says 2 melds are exposed: trust the player.
        Assert.Equal(4, HandShape.MaxShanten(13, 2));
    }

    [Fact]
    public void TwoTileHandCannotReportEightShantenAsPlausible()
    {
        // The bug this guards: 2 tiles + 4 implied melds is "legal" by size, so a frame
        // that missed nine tiles used to surface as a confident 向听 8 recommendation.
        Assert.True(HandShape.IsPlayable(2));
        Assert.Equal(2, HandShape.MaxShanten(2));
        Assert.False(8 <= HandShape.MaxShanten(2));
    }

    [Theory]
    [InlineData(13, 13)]
    [InlineData(13, 14)]   // drew
    [InlineData(14, 13)]   // discarded
    [InlineData(13, 10)]   // meld revealed
    [InlineData(10, 11)]   // drew after the meld
    [InlineData(14, 11)]   // concealed kong
    public void NormalHandMovementsArePlausible(int previous, int current) =>
        Assert.True(HandShape.IsPlausibleStep(previous, current));

    [Theory]
    [InlineData(13, 7)]    // covered hand: 7 = 13-2*3 still looks legal
    [InlineData(13, 1)]    // only the far edge of the hand left visible
    [InlineData(8, 1)]
    [InlineData(7, 13)]    // a jump *up* of six is just as impossible
    public void SwallowedOrInventedTilesAreRefused(int previous, int current) =>
        Assert.False(HandShape.IsPlausibleStep(previous, current));

    [Fact]
    public void FirstReadIsAlwaysPlausible() =>
        Assert.True(HandShape.IsPlausibleStep(0, 5));
}
