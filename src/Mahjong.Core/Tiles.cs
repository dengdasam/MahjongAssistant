namespace Mahjong.Core;

/// <summary>
/// Which naming convention the 42-class YOLO model was trained with.
///
/// Some mirrors of the MJ-6731 dataset document B=万, C=条, D=筒, but the
/// bundled weights clearly do not follow that. Verified on real frames from
/// 欢乐麻将 by cropping every detection and comparing the label with the tile
/// face: "2B" is two green bamboo sticks (二条), "9B" is nine bamboo sticks
/// (九条) and "9C" is a 万-character tile (九万). So the letters are English
/// acronyms after all — B=Bamboo(条), C=Character(万), D=Dot(筒) — which is
/// what the original Python port did. Both readings stay switchable.
/// </summary>
public enum YoloSuitMap
{
    /// <summary>B=万, C=条, D=筒 — the convention some dataset mirrors document.</summary>
    Dataset,

    /// <summary>B=条, C=万, D=筒 — verified against live frames, and the default.</summary>
    Legacy,
}

/// <summary>
/// Tile encoding identical to the original Python module:
/// 0-8 万, 9-17 筒, 18-26 条, 27-33 东南西北中发白, 34-41 花牌.
/// Flowers (34-41) are removed from the hand and replaced by a draw.
/// </summary>
public static class Tiles
{
    public const int KindCount = 34;
    public const int NameCount = 42;
    public const int CopiesPerTile = 4;

    public static readonly int[] Orphans = { 0, 8, 9, 17, 18, 26, 27, 28, 29, 30, 31, 32, 33 };

    /// <summary>
    /// Label → suit convention used by <see cref="FromYoloLabel(string)"/>.
    /// Set once at startup from appsettings.json; the overload taking an explicit
    /// <see cref="YoloSuitMap"/> is pure and used by tests.
    /// Default is <see cref="YoloSuitMap.Legacy"/> because that is what the
    /// bundled weights actually encode (verified on live frames).
    /// </summary>
    public static YoloSuitMap SuitMap { get; set; } = YoloSuitMap.Legacy;

    public static readonly string[] Names = BuildNames();

    private static readonly HashSet<string> HonorLabels = new(StringComparer.Ordinal)
    {
        "EW", "SW", "WW", "NW", "RD", "GD", "WD"
    };

    /// <summary>East/South/West/North wind and the three dragons (中发白).</summary>
    public static bool IsHonorLabel(string label) => HonorLabels.Contains(label);

    private static string[] BuildNames()
    {
        var names = new List<string>(NameCount);
        for (var i = 1; i <= 9; i++) names.Add($"{i}万");
        for (var i = 1; i <= 9; i++) names.Add($"{i}筒");
        for (var i = 1; i <= 9; i++) names.Add($"{i}条");
        foreach (var c in "东南西北中发白") names.Add(c.ToString());
        foreach (var c in "春夏秋冬梅兰竹菊") names.Add(c.ToString());
        return names.ToArray();
    }

    public static int IdOf(string name) => Array.IndexOf(Names, name);

    /// <summary>
    /// Suit index for display grouping: 0 万, 1 筒, 2 条, 3 字, 4 花.
    /// </summary>
    public static int Suit(int tile) => tile switch
    {
        < 9 => 0,
        < 18 => 1,
        < 27 => 2,
        < 34 => 3,
        _ => 4,
    };

    /// <summary>
    /// Map a 42-class YOLO label to a tile id using the configured
    /// <see cref="SuitMap"/>. Returns -1 for flowers / unknown labels.
    /// EW..WD are the honours (东南西北中发白); 1F-4F / 1S-4S are the eight
    /// flower/season tiles and are removed from the hand, as in the original.
    /// </summary>
    public static int FromYoloLabel(string label) => FromYoloLabel(label, SuitMap);

    /// <summary>Pure overload so tests can cover both conventions without global state.</summary>
    public static int FromYoloLabel(string label, YoloSuitMap map)
    {
        if (string.IsNullOrEmpty(label)) return -1;
        switch (label)
        {
            case "EW": return 27; // 东
            case "SW": return 28; // 南
            case "WW": return 29; // 西
            case "NW": return 30; // 北
            case "RD": return 31; // 中
            case "GD": return 32; // 发
            case "WD": return 33; // 白
        }
        if (label.Length >= 2 && char.IsDigit(label[0]))
        {
            var number = label[0] - '0';
            if (number is < 1 or > 9) return -1;
            var suffix = label[1];
            return map == YoloSuitMap.Dataset
                ? suffix switch
                {
                    'B' => number - 1,        // 万
                    'C' => 18 + number - 1,  // 条
                    'D' => 9 + number - 1,   // 筒
                    _ => -1                  // 花牌 1F-4F / 1S-4S
                }
                : suffix switch
                {
                    'B' => 18 + number - 1,  // 条
                    'C' => number - 1,       // 万
                    'D' => 9 + number - 1,   // 筒
                    _ => -1
                };
        }
        return -1;
    }

    /// <summary>
    /// Choose the first playable tile from a score-ranked list of YOLO labels.
    /// Flower/season labels are skipped rather than dropping the whole box, so a
    /// 红中/发财/白板 that came second to a flower label is still recovered.
    /// Returns (-1) when every plausible class is a flower or unknown.
    /// </summary>
    public static (string Label, int TileId, float Score) PickPlayable(
        IEnumerable<(string Label, float Score)> ranked, float floor, YoloSuitMap map)
    {
        foreach (var (label, score) in ranked)
        {
            if (score < floor) break;
            var id = FromYoloLabel(label, map);
            if (id >= 0) return (label, id, score);
        }
        return (string.Empty, -1, 0f);
    }

    /// <summary>
    /// Same as <see cref="PickPlayable"/> but restricted to the seven honour labels.
    /// Used for sub-threshold anchors that were admitted solely because an honour
    /// class was strong; emitting a number tile from such an anchor would turn
    /// background noise into phantom hand tiles.
    /// </summary>
    public static (string Label, int TileId, float Score) PickHonor(
        IEnumerable<(string Label, float Score)> ranked, float floor, YoloSuitMap map)
    {
        foreach (var (label, score) in ranked)
        {
            if (score < floor) break;
            if (!IsHonorLabel(label)) continue;
            var id = FromYoloLabel(label, map);
            if (id >= 0) return (label, id, score);
        }
        return (string.Empty, -1, 0f);
    }

    /// <summary>Count physical tiles 0-33; flowers are ignored, as in the original.</summary>
    public static int[] Count(IEnumerable<int> tiles)
    {
        var counts = new int[KindCount];
        foreach (var t in tiles)
        {
            if (t >= 0 && t < KindCount) counts[t]++;
        }
        return counts;
    }

    public static bool IsOrphan(int tile) => Array.IndexOf(Orphans, tile) >= 0;
}
