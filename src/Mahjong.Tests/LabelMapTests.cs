using Mahjong.Core;
using Xunit;

namespace Mahjong.Tests;

/// <summary>
/// The 42-class label → tile mapping and the "don't drop a box just because a
/// flower label won" recovery. Both are pure functions so no ONNX session is
/// needed and the global convention switch cannot leak between tests.
/// </summary>
public class LabelMapTests
{
    [Theory]
    [InlineData("1B", 0, "1万")]
    [InlineData("5B", 4, "5万")]
    [InlineData("9B", 8, "9万")]
    [InlineData("1C", 18, "1条")]
    [InlineData("5C", 22, "5条")]
    [InlineData("9C", 26, "9条")]
    [InlineData("1D", 9, "1筒")]
    [InlineData("5D", 13, "5筒")]
    [InlineData("9D", 17, "9筒")]
    public void DatasetConventionMapsSuits(string label, int expectedId, string expectedName)
    {
        var id = Tiles.FromYoloLabel(label, YoloSuitMap.Dataset);
        Assert.Equal(expectedId, id);
        Assert.Equal(expectedName, Tiles.Names[id]);
    }

    [Theory]
    [InlineData("1B", 18, "1条")]
    [InlineData("9B", 26, "9条")]
    [InlineData("1C", 0, "1万")]
    [InlineData("9C", 8, "9万")]
    [InlineData("1D", 9, "1筒")]
    [InlineData("9D", 17, "9筒")]
    public void LegacyConventionKeepsTheOriginalReading(string label, int expectedId, string expectedName)
    {
        var id = Tiles.FromYoloLabel(label, YoloSuitMap.Legacy);
        Assert.Equal(expectedId, id);
        Assert.Equal(expectedName, Tiles.Names[id]);
    }

    /// <summary>
    /// Pins the default (the global the app actually uses). Settled empirically by
    /// cropping every detection on a live 欢乐麻将 frame and comparing label with
    /// tile face: "2B" showed two bamboo sticks, "9B" nine bamboo sticks, "9C" a
    /// 万-character tile and "9D" circles. So B=条, C=万, D=筒.
    /// </summary>
    [Fact]
    public void DefaultConventionIsBambooCharacterDot()
    {
        Assert.Equal(YoloSuitMap.Legacy, Tiles.SuitMap);
        Assert.Equal("2条", Tiles.Names[Tiles.FromYoloLabel("2B")]);
        Assert.Equal("9条", Tiles.Names[Tiles.FromYoloLabel("9B")]);
        Assert.Equal("9万", Tiles.Names[Tiles.FromYoloLabel("9C")]);
        Assert.Equal("9筒", Tiles.Names[Tiles.FromYoloLabel("9D")]);
    }

    /// <summary>The two readings differ only by exchanging 万 and 条; 筒 is identical.</summary>
    [Theory]
    [InlineData("1B")]
    [InlineData("5B")]
    [InlineData("9B")]
    [InlineData("1C")]
    [InlineData("5C")]
    [InlineData("9C")]
    [InlineData("1D")]
    [InlineData("9D")]
    public void OnlyWanAndTiaoAreSwapped(string label)
    {
        var dataset = Tiles.FromYoloLabel(label, YoloSuitMap.Dataset);
        var legacy = Tiles.FromYoloLabel(label, YoloSuitMap.Legacy);
        if (label.EndsWith('D')) Assert.Equal(dataset, legacy);
        else Assert.Equal(18, Math.Abs(dataset - legacy));
    }

    [Theory]
    [InlineData("EW", 27, "东")]
    [InlineData("SW", 28, "南")]
    [InlineData("WW", 29, "西")]
    [InlineData("NW", 30, "北")]
    [InlineData("RD", 31, "中")]
    [InlineData("GD", 32, "发")]
    [InlineData("WD", 33, "白")]
    public void HonoursMapInBothConventions(string label, int expectedId, string expectedName)
    {
        Assert.Equal(expectedId, Tiles.FromYoloLabel(label, YoloSuitMap.Dataset));
        Assert.Equal(expectedId, Tiles.FromYoloLabel(label, YoloSuitMap.Legacy));
        Assert.Equal(expectedName, Tiles.Names[expectedId]);
        Assert.True(Tiles.IsHonorLabel(label));
    }

    [Theory]
    [InlineData("1F")]
    [InlineData("4F")]
    [InlineData("1S")]
    [InlineData("4S")]
    public void FlowerAndSeasonLabelsAreNotPlayable(string label)
    {
        Assert.Equal(-1, Tiles.FromYoloLabel(label, YoloSuitMap.Dataset));
        Assert.Equal(-1, Tiles.FromYoloLabel(label, YoloSuitMap.Legacy));
        Assert.False(Tiles.IsHonorLabel(label));
    }

    [Theory]
    [InlineData("1B")]
    [InlineData("9D")]
    [InlineData("")]
    [InlineData("??")]
    public void NonHonourLabelsAreNotRescued(string label) => Assert.False(Tiles.IsHonorLabel(label));

    [Fact]
    public void TopClassWinsWhenItIsPlayable()
    {
        var ranked = new[] { ("1B", 0.82f), ("1C", 0.11f) };
        var (label, id, score) = Tiles.PickPlayable(ranked, 0.12f, YoloSuitMap.Dataset);
        Assert.Equal("1B", label);
        Assert.Equal(0, id); // 1万
        Assert.Equal(0.82f, score, 3);
    }

    [Theory]
    [InlineData("RD", 31, "中")]
    [InlineData("GD", 32, "发")]
    [InlineData("WD", 33, "白")]
    [InlineData("EW", 27, "东")]
    public void HonourBehindAFlowerLabelIsRecovered(string honour, int expectedId, string expectedName)
    {
        // Exactly the failure mode behind "中发白识别不了": the flower label wins
        // top-1, the original code dropped the whole box.
        var ranked = new[] { ("1F", 0.31f), (honour, 0.22f), ("5B", 0.05f) };
        var (label, id, score) = Tiles.PickPlayable(ranked, 0.12f, YoloSuitMap.Dataset);
        Assert.Equal(honour, label);
        Assert.Equal(expectedId, id);
        Assert.Equal(expectedName, Tiles.Names[id]);
        Assert.Equal(0.22f, score, 3);
    }

    [Fact]
    public void AllFlowerCandidatesStillProduceNoTile()
    {
        var ranked = new[] { ("2F", 0.40f), ("3S", 0.28f), ("1S", 0.15f) };
        var (_, id, _) = Tiles.PickPlayable(ranked, 0.12f, YoloSuitMap.Dataset);
        Assert.Equal(-1, id);
    }

    [Fact]
    public void CandidatesBelowTheFloorAreIgnored()
    {
        var ranked = new[] { ("1F", 0.20f), ("RD", 0.09f) };
        var (_, id, _) = Tiles.PickPlayable(ranked, 0.12f, YoloSuitMap.Dataset);
        Assert.Equal(-1, id);
    }

    [Fact]
    public void SuitConventionChangesWhichTileIsRecovered()
    {
        var ranked = new[] { ("2B", 0.55f) };
        Assert.Equal(1, Tiles.PickPlayable(ranked, 0.12f, YoloSuitMap.Dataset).TileId);   // 2万
        Assert.Equal(19, Tiles.PickPlayable(ranked, 0.12f, YoloSuitMap.Legacy).TileId);  // 2条
    }

    [Fact]
    public void RescuedAnchorEmitsOnlyTheHonour()
    {
        // A background anchor admitted by honour rescue must never become a
        // number tile just because that class happened to score slightly higher.
        var ranked = new[] { ("7D", 0.24f), ("WD", 0.21f), ("1F", 0.09f) };
        var (label, id, score) = Tiles.PickHonor(ranked, 0.20f, YoloSuitMap.Dataset);
        Assert.Equal("WD", label);
        Assert.Equal(33, id); // 白
        Assert.Equal(0.21f, score, 3);
    }

    [Fact]
    public void RescuedAnchorWithoutAQualifyingHonourEmitsNothing()
    {
        var ranked = new[] { ("7D", 0.24f), ("WD", 0.18f), ("1F", 0.09f) };
        Assert.Equal(-1, Tiles.PickHonor(ranked, 0.20f, YoloSuitMap.Dataset).TileId);
    }

    [Fact]
    public void RescueFloorIsStricterThanTheRunnerUpFloor()
    {
        // A 0.13 honour is a plausible runner-up on a strong box, but must not
        // justify admitting a whole sub-threshold anchor of its own.
        var ranked = new[] { ("1F", 0.31f), ("RD", 0.13f) };
        Assert.Equal(31, Tiles.PickPlayable(ranked, 0.12f, YoloSuitMap.Dataset).TileId);
        Assert.Equal(-1, Tiles.PickHonor(ranked, 0.20f, YoloSuitMap.Dataset).TileId);
    }
}
