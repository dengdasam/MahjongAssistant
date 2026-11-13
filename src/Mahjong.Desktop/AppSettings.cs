using System.IO;
using System.Text.Json;
using Mahjong.Core;

namespace Mahjong.Desktop;

public sealed record AppSettings
{
    public string ModelPath { get; init; } = string.Empty;
    public string ClassesPath { get; init; } = string.Empty;
    public double Confidence { get; init; } = 0.25;
    public double Iou { get; init; } = 0.45;
    public int IntervalMs { get; init; } = 1000;

    /// <summary>Second-chance threshold, only used when a frame yields too few tiles.</summary>
    public double LowConfidence { get; init; } = 0.12;

    /// <summary>
    /// Which 42-class label convention the weights use:
    /// "legacy"  = B/条, C/万, D/筒 — what the bundled weights actually encode
    ///             (verified by cropping live detections: 2B=二条, 9B=九条, 9C=九万),
    /// "dataset" = B/万, C/条, D/筒 — what some dataset mirrors document.
    /// The two differ only by swapping 万 and 条; switch if suits look swapped.
    /// </summary>
    public string LabelSuitMap { get; init; } = "legacy";

    /// <summary>Floor for accepting a runner-up class when top-1 is a flower, and for honour tiles.</summary>
    public double RescueConfidence { get; init; } = 0.12;

    /// <summary>
    /// Let a small, capped number of low-scoring 中发白/风牌 anchors past the global
    /// confidence threshold. Off by default: the low-confidence ladder pass already
    /// recovers faint honours without polluting the primary pass.
    /// </summary>
    public bool HonorRescue { get; init; } = false;

    /// <summary>Write the recognised hand (tile names) to the diagnostic log whenever it changes.</summary>
    public bool LogHandDetails { get; init; } = true;

    /// <summary>
    /// How table pixels are read: "screen" (default, needs an unoccluded window),
    /// "print" / "auto" (try PrintWindow first so a covered window can still be read,
    /// with automatic fallback when the window renders blank).
    /// </summary>
    public string CaptureMode { get; init; } = "screen";

    /// <summary>Crop the hand band and re-run the detector so tiles get more pixels.</summary>
    public bool AdaptiveRefine { get; init; } = true;

    /// <summary>
    /// Which edge holds your own hand: "bottom" (default), "top", "left", "right",
    /// or "auto" for the largest row on any edge. Keep the pin unless the game draws
    /// your hand somewhere else — "auto" will hand you an opponent's row as soon as
    /// your own is covered.
    /// </summary>
    public string HandEdge { get; init; } = "bottom";

    /// <summary>Retry a frame with <see cref="LowConfidence"/> before giving up on it.</summary>
    public bool DeepRetry { get; init; } = true;

    /// <summary>Frames a changed hand must repeat before it replaces the shown one (1 = off).</summary>
    public int HandStableFrames { get; init; } = 2;

    /// <summary>Exposed melds (碰/吃/杠): -1 = infer from the detected hand size, 0..4 = force.</summary>
    public int OpenMelds { get; init; } = HandShape.AutoInfer;

    /// <summary>
    /// Tile width in model-input pixels that the network detects best (measured ≈22).
    /// Frames with smaller tiles get cropped to match; bigger ones are left alone.
    /// </summary>
    public double TargetTilePixels { get; init; } = 22;

    /// <summary>Start reading as soon as a game window is found.</summary>
    public bool AutoStart { get; init; } = true;

    /// <summary>
    /// Title / process keywords used to auto-pick the table window. Deliberately
    /// excludes the bare "微信": when the table is closed or minimised, that keyword
    /// makes the app silently attach to the WeChat chat window and read chat UI as
    /// tiles. Add it back only if the game itself really runs inside WeChat.
    /// </summary>
    public string[] WindowKeywords { get; init; } =
    {
        "微乐", "麻将", "wechat", "mahjong", "mumu", "模拟器", "夜神", "雷电"
    };

    /// <summary>How often to look for the window again while auto mode is idle.</summary>
    public int AutoRescanMs { get; init; } = 3000;

    /// <summary>Delay before the first auto attach, giving the UI time to appear.</summary>
    public int AutoStartDelayMs { get; init; } = 700;

    /// <summary>
    /// Skip inference while the hand area is pixel-identical to the last frame.
    /// Saves the whole 250–800 ms pass when nothing on the table moved.
    /// </summary>
    public bool StaticSkip { get; init; } = true;

    /// <summary>Consecutive skips before one inference is forced anyway.</summary>
    public int StaticSkipMax { get; init; } = 20;

    /// <summary>Follow the table window when it is moved or resized.</summary>
    public bool FollowWindow { get; init; } = true;

    /// <summary>Diagnostic log path; relative paths resolve next to the exe.</summary>
    public string LogPath { get; init; } = "logs/mahjong-assistant.log";

    public static AppSettings Load()
    {
        var path = Path.Combine(AppContext.BaseDirectory, "appsettings.json");
        var settings = new AppSettings();
        if (File.Exists(path))
        {
            try
            {
                settings = JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(path),
                    new JsonSerializerOptions { PropertyNameCaseInsensitive = true }) ?? new AppSettings();
            }
            catch
            {
                settings = new AppSettings();
            }
        }

        return settings with
        {
            ModelPath = Resolve(settings.ModelPath, "assets/weights.onnx"),
            ClassesPath = Resolve(settings.ClassesPath, "assets/class_names.txt"),
            WindowKeywords = settings.WindowKeywords is { Length: > 0 }
                ? settings.WindowKeywords
                : new AppSettings().WindowKeywords,
            IntervalMs = Math.Clamp(settings.IntervalMs, 200, 10_000),
            AutoRescanMs = Math.Clamp(settings.AutoRescanMs, 500, 60_000),
            HandStableFrames = Math.Clamp(settings.HandStableFrames, 1, 10),
            OpenMelds = Math.Clamp(settings.OpenMelds, HandShape.AutoInfer, HandShape.MaxOpenMelds),
            StaticSkipMax = Math.Clamp(settings.StaticSkipMax, 1, 200),
            TargetTilePixels = Math.Clamp(settings.TargetTilePixels, 8, 120),
            Confidence = Math.Clamp(settings.Confidence, 0.02, 0.95),
            LowConfidence = Math.Clamp(settings.LowConfidence, 0.02, 0.95),
            RescueConfidence = Math.Clamp(settings.RescueConfidence, 0.02, 0.95),
            Iou = Math.Clamp(settings.Iou, 0.05, 0.95),
            LabelSuitMap = string.Equals(settings.LabelSuitMap, "dataset", StringComparison.OrdinalIgnoreCase)
                ? "dataset"
                : "legacy",
            CaptureMode = settings.CaptureMode?.Trim().ToLowerInvariant() switch
            {
                "print" or "auto" => "auto",
                _ => "screen",
            },
            HandEdge = settings.HandEdge?.Trim().ToLowerInvariant() switch
            {
                "top" or "left" or "right" or "auto" => settings.HandEdge.Trim().ToLowerInvariant(),
                _ => "bottom",
            },
        };

    }

    /// <summary>Detector knobs derived from the JSON so Vision stays settings-agnostic.</summary>
    public Mahjong.Vision.DetectorOptions ToDetectorOptions() => new()
    {
        Confidence = (float)Confidence,
        Iou = (float)Iou,
        LowConfidence = (float)LowConfidence,
        AdaptiveRefine = AdaptiveRefine,
        DeepRetry = DeepRetry,
        TargetTilePixels = (float)TargetTilePixels,
        RescueConfidence = (float)RescueConfidence,
        HonorRescue = HonorRescue,
        HandEdge = HandEdge,
    };

    /// <summary>Relative paths are resolved against the executable directory.</summary>
    private static string Resolve(string value, string fallback)
    {
        var target = string.IsNullOrWhiteSpace(value) ? fallback : value;
        return Path.IsPathRooted(target) ? target : Path.Combine(AppContext.BaseDirectory, target);
    }
}
