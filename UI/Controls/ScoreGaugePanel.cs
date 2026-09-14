using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace CaseBattleHelper.UI.Controls;

public sealed class ScoreGaugePanel : Panel
{
    private double _score;
    private Color _barColor = UITheme.StateColors["COLD"].Bar;

    public ScoreGaugePanel()
    {
        Height = 12;
        DoubleBuffered = true;
    }

    public void UpdateScore(double score, Color barColor)
    {
        _score = score;
        _barColor = barColor;
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        Graphics g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;

        var bgRect = new Rectangle(0, 2, Width, Height - 4);
        using (var bgBrush = new SolidBrush(Color.FromArgb(10, 10, 20)))
        {
            UITheme.FillRoundedRectangle(g, bgBrush, bgRect, 4);
        }

        int fillWidth = Math.Max(4, (int)(Width * Math.Clamp(_score, 0.0, 100.0) / 100.0));
        var fillRect = new Rectangle(0, 2, fillWidth, Height - 4);
        using (var fillBrush = new SolidBrush(_barColor))
        {
            UITheme.FillRoundedRectangle(g, fillBrush, fillRect, 4);
        }
    }
}
