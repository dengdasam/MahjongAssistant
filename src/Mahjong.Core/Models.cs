using System.Text.Json.Serialization;

namespace Mahjong.Core;

/// <summary>Shape mirrors the Python dicts so golden vectors can be compared field by field.</summary>
public sealed record TileCount(
    [property: JsonPropertyName("tile")] string Tile,
    [property: JsonPropertyName("remaining")] int Remaining);

public sealed record RiskResult(
    [property: JsonPropertyName("level")] string Level,
    [property: JsonPropertyName("evidence")] IReadOnlyList<string> Evidence,
    [property: JsonPropertyName("score_internal")] double ScoreInternal);

public sealed record OpponentRisk(
    [property: JsonPropertyName("seat")] int Seat,
    [property: JsonPropertyName("level")] string Level,
    [property: JsonPropertyName("evidence")] IReadOnlyList<string> Evidence,
    [property: JsonPropertyName("score_internal")] double ScoreInternal);

public sealed record DiscardOption(
    [property: JsonPropertyName("discard")] int Discard,
    [property: JsonPropertyName("tile")] string Tile,
    [property: JsonPropertyName("shanten")] int Shanten,
    [property: JsonPropertyName("waits")] IReadOnlyList<TileCount> Waits,
    [property: JsonPropertyName("improving_tiles")] IReadOnlyList<TileCount> ImprovingTiles,
    [property: JsonPropertyName("ukeire")] int Ukeire,
    [property: JsonPropertyName("risk_summary")] string RiskSummary,
    [property: JsonPropertyName("opponent_risk")] IReadOnlyList<OpponentRisk> OpponentRisk);

/// <summary>
/// One YOLO detection mapped into the tile domain. The trailing fields are
/// diagnostics: <c>RawClass</c>/<c>RawLabel</c> describe the model's top-1
/// class, while <c>Alternatives</c> lists the ranked class scores that were
/// considered (useful when a flower label was skipped in favour of a honour).
/// </summary>
public sealed record TileDetection(
    int TileId,
    string Label,
    float Confidence,
    float X,
    float Y,
    float Width,
    float Height,
    int RawClass = -1,
    string RawLabel = "",
    string Alternatives = "");
