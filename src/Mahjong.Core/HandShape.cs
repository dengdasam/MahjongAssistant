namespace Mahjong.Core;

/// <summary>
/// Hand-size rules once exposed melds (碰/吃/杠) are taken into account.
/// A logical hand is always 13 tiles (waiting to draw) or 14 (just drew); every
/// exposed meld removes three concealed tiles, so a late-game hand is
/// 13/14 - 3*m for m = 0..4. The analyser already accepts <c>openMelds</c>,
/// so the only missing piece is inferring it from what the camera actually saw.
/// </summary>
public static class HandShape
{
    public const int HandTiles = 13;
    public const int DrawnTiles = 14;
    public const int MaxOpenMelds = 4;

    /// <summary>Sentinel for appsettings: infer melds from the detected hand size.</summary>
    public const int AutoInfer = -1;

    /// <summary>Infer exposed melds from the concealed tile count; -1 means the count is illegal.</summary>
    public static int InferOpenMelds(int handCount)
    {
        if (handCount <= 0 || handCount > DrawnTiles) return -1;
        var melds = (DrawnTiles - handCount) / 3;
        if (melds < 0 || melds > MaxOpenMelds) return -1;
        return handCount + melds * 3 is HandTiles or DrawnTiles ? melds : -1;
    }

    /// <summary>Can this concealed tile count be analysed at all?</summary>
    public static bool IsPlayable(int handCount) => InferOpenMelds(handCount) >= 0;

    /// <summary>Validate an explicitly configured meld count against what the camera saw.</summary>
    public static bool IsPlayable(int handCount, int openMelds) =>
        openMelds >= 0 && openMelds <= MaxOpenMelds &&
        handCount + openMelds * 3 is HandTiles or DrawnTiles;

    /// <summary>True when the hand holds the drawn tile and is about to discard.</summary>
    public static bool IsDrawn(int handCount) => IsPlayable(handCount) && handCount % 3 == 2;

    /// <summary>The pre-meld case, kept for the detector ladder's early exit.</summary>
    public static bool IsFullHand(int handCount) => handCount is HandTiles or DrawnTiles;

    /// <summary>Three tiles leave the hand at once when a meld is revealed.</summary>
    public const int MaxStepDown = 3;

    /// <summary>A draw is +1; +2 only appears when one read lands between two actions.</summary>
    public const int MaxStepUp = 2;

    /// <summary>
    /// Can the hand have changed from <paramref name="previousCount"/> to
    /// <paramref name="currentCount"/> in one read? Discard -1, draw +1, meld reveal -3.
    /// A larger swing means the tiles are not the hand: normally another window sliding
    /// over the table, whose pixels the detector happily finds tiles in. This matters
    /// because the counts such a frame produces (7 = 13-2*3, 1 = 13-4*3) are all legal.
    /// </summary>
    public static bool IsPlausibleStep(int previousCount, int currentCount)
    {
        if (previousCount <= 0) return true;
        var delta = currentCount - previousCount;
        return delta >= -MaxStepDown && delta <= MaxStepUp;
    }

    /// <summary>
    /// Ceiling on shanten for a hand of this size. A 13-tile hand cannot exceed 6
    /// shanten, and every exposed meld removes one more set that could be missing,
    /// so the ceiling drops by one per meld. Anything above this is a misread, not a
    /// hopeless hand: the tell-tale is a tiny count (2 tiles + 4 implied melds is
    /// "legal" by size alone) producing something like 8 shanten.
    /// </summary>
    /// <param name="handCount">Concealed tiles the camera read.</param>
    /// <param name="openMelds">Known meld count; <see cref="AutoInfer"/> derives it from the tile count.</param>
    public static int MaxShanten(int handCount, int openMelds = AutoInfer)
    {
        var melds = openMelds >= 0 ? openMelds : InferOpenMelds(handCount);
        return melds < 0 ? 6 : Math.Clamp(6 - melds, 1, 6);
    }

    public static string Describe(int handCount)
    {
        var melds = InferOpenMelds(handCount);
        if (melds < 0) return "张数不合法";
        var state = IsDrawn(handCount) ? "已摸牌" : "待摸牌";
        return melds == 0 ? $"门清 · {state}" : $"{melds} 副露 · {state}";
    }

    /// <summary>All legal concealed counts, for diagnostics and UI hints.</summary>
    public static string LegalCountsHint =>
        string.Join("/", Enumerable.Range(0, MaxOpenMelds + 1)
            .SelectMany(m => new[] { HandTiles - 3 * m, DrawnTiles - 3 * m })
            .OrderBy(x => x));
}
