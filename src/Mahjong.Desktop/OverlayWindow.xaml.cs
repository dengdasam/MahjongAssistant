using System.Windows;
using System.Windows.Input;
using Mahjong.Core;
using Mahjong.Vision;

namespace Mahjong.Desktop;

public partial class OverlayWindow : Window
{
    public OverlayWindow()
    {
        InitializeComponent();
    }

    /// <summary>
    /// Place the card beside the game window, clamped to that monitor's work area.
    /// All inputs are physical pixels (as Win32 reports them); the conversion to
    /// WPF's device-independent units happens inside <see cref="OverlayGeometry"/>.
    /// </summary>
    public void PlaceNear(NativeWindow.Rect target, NativeWindow.Rect workArea, int dpi = 96)
    {
        if (target.Width <= 0 || target.Height <= 0) return;

        var (left, top) = OverlayGeometry.Beside(target, workArea, dpi, ActualWidth > 0 ? ActualWidth : 220);
        Left = left;
        Top = top;
    }

    /// <param name="planOnly">
    /// True when the hand is in the waiting state (13 tiles, nothing drawn yet): the tile
    /// shown is a plan for the next discard, not an instruction — say so, or the card
    /// reads as live advice when the player is still waiting to draw.
    /// </param>
    public void UpdateCard(DiscardOption? option, bool planOnly = false)
    {
        if (option is null)
        {
            TileText.Text = "—";
            DetailText.Text = "等待识别";
            AltText.Text = string.Empty;
            StageText.Text = string.Empty;
            return;
        }

        TileText.Text = option.Tile;
        DetailText.Text = planOnly
            ? $"预备弃牌 · 摸牌后可保留进张 {option.Ukeire} 张"
            : $"向听 {option.Shanten} · 进张 {option.Ukeire} 张";
        AltText.Text = option.OpponentRisk.Count > 0
            ? $"点炮风险 {option.RiskSummary}（启发式档位）"
            : string.Empty;
        StageText.Text = option.Waits.Count > 0 ? "听牌" : planOnly ? "待摸牌" : string.Empty;
    }

    /// <summary>
    /// Show a state message instead of a discard. Stale advice left on screen while
    /// the table is covered reads as a live recommendation, which is worse than none.
    /// </summary>
    public void ShowNotice(string message)
    {
        TileText.Text = "—";
        DetailText.Text = message;
        AltText.Text = string.Empty;
        StageText.Text = string.Empty;
    }

    private void OnDrag(object sender, MouseButtonEventArgs e)
    {
        if (e.LeftButton == MouseButtonState.Pressed) DragMove();
    }
}
