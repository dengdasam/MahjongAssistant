using System.Globalization;
using System.Text.Json;
using Mahjong.Core;
using Mahjong.Vision;
using Xunit;

namespace Mahjong.Tests;

/// <summary>
/// Diffs the C# port of <c>choose_hand</c> against vectors produced by running
/// the original .pyc code object, so the hand-row heuristic is verified rather
/// than re-invented.
/// </summary>
public class HandRowTests
{
    private static readonly string VectorPath =
        Path.Combine(AppContext.BaseDirectory, "hand_row_vectors.json");

    public static TheoryData<int> CaseIndexes()
    {
        var data = new TheoryData<int>();
        var count = JsonDocument.Parse(File.ReadAllText(VectorPath))
            .RootElement.GetProperty("cases").GetArrayLength();
        for (var i = 0; i < count; i++) data.Add(i);
        return data;
    }

    [Theory]
    [MemberData(nameof(CaseIndexes))]
    public void MatchesOriginalChooseHand(int index)
    {
        var root = JsonDocument.Parse(File.ReadAllText(VectorPath)).RootElement;
        var testCase = root.GetProperty("cases")[index];

        var width = testCase.GetProperty("width").GetInt32();
        var height = testCase.GetProperty("height").GetInt32();

        var detections = testCase.GetProperty("detections").EnumerateArray()
            .Select(d =>
            {
                var box = d.GetProperty("bbox");
                return new TileDetection(
                    0,
                    string.Empty,
                    (float)d.GetProperty("confidence").GetDouble(),
                    (float)box[0].GetDouble(),
                    (float)box[1].GetDouble(),
                    (float)box[2].GetDouble(),
                    (float)box[3].GetDouble());
            })
            .ToList();

        var selection = HandRowSelector.Select(detections, width, height);
        var expected = testCase.GetProperty("expected");

        Assert.Equal(expected.GetProperty("edge").GetString(), selection.Edge);
        Assert.Equal(Describe(expected.GetProperty("row")), Describe(selection.Row));

        var counts = expected.GetProperty("counts");
        Assert.Equal(counts.GetProperty("下").GetInt32(), selection.Counts.Bottom);
        Assert.Equal(counts.GetProperty("上").GetInt32(), selection.Counts.Top);
        Assert.Equal(counts.GetProperty("左").GetInt32(), selection.Counts.Left);
        Assert.Equal(counts.GetProperty("右").GetInt32(), selection.Counts.Right);
    }

    /// <summary>
    /// The live failure this guards: the table covered from the bottom, so the player's
    /// own row vanished and the auto rule handed back two tiles from the left edge —
    /// an opponent's row — as if it were the hand.
    /// </summary>
    [Fact]
    public void PinnedBottomKeepsAnEmptyHandRatherThanBorrowAnotherEdge()
    {
        const int width = 1000, height = 700;
        var detections = new List<TileDetection>
        {
            Tile(6, 300), Tile(6, 360), Tile(6, 420),   // left edge: three tiles
        };

        var auto = HandRowSelector.Select(detections, width, height);
        Assert.Equal("左", auto.Edge);
        Assert.Equal(3, auto.Row.Count);

        var pinned = HandRowSelector.Select(detections, width, height, "bottom");
        Assert.Equal("下", pinned.Edge);
        Assert.Empty(pinned.Row);
        Assert.Equal(3, pinned.Counts.Left);   // still reported, for diagnostics
    }

    [Fact]
    public void PinnedBottomBeatsALongerRowOnAnotherEdge()
    {
        const int width = 1000, height = 700;
        var detections = new List<TileDetection>
        {
            Tile(6, 200), Tile(6, 260), Tile(6, 320),                  // left, three tiles
            Tile(300, 640), Tile(360, 640),                            // bottom, two tiles
        };

        var pinned = HandRowSelector.Select(detections, width, height, "bottom");
        Assert.Equal("下", pinned.Edge);
        Assert.Equal(2, pinned.Row.Count);
        Assert.All(pinned.Row, d => Assert.True(d.Y >= height * 0.8f));
    }

    [Theory]
    [InlineData("auto", "左")]
    [InlineData("bottom", "下")]
    [InlineData("top", "上")]
    [InlineData("left", "左")]
    [InlineData("right", "右")]
    [InlineData("下", "下")]
    public void EdgeNamesAreAcceptedInBothLanguages(string setting, string expectedEdge)
    {
        const int width = 1000, height = 700;
        var detections = new List<TileDetection> { Tile(6, 200), Tile(6, 260) };

        Assert.Equal(expectedEdge, HandRowSelector.Select(detections, width, height, setting).Edge);
    }

    private static TileDetection Tile(float x, float y) =>
        new(0, string.Empty, 0.9f, x, y, 40f, 56f);

    private static string Describe(JsonElement boxes) =>
        string.Join("|", boxes.EnumerateArray().Select(b =>
            string.Join(",", b.EnumerateArray().Select(v => v.GetDouble().ToString("F3", CultureInfo.InvariantCulture)))));

    private static string Describe(IReadOnlyList<TileDetection> detections) =>
        string.Join("|", detections.Select(d => string.Join(",",
            new[] { d.X, d.Y, d.Width, d.Height }.Select(v => v.ToString("F3", CultureInfo.InvariantCulture)))));
}
