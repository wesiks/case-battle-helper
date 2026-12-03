using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Windows.Forms;

namespace CaseBattleHelper.UI.Controls;

public sealed class HeaderPanel : Panel
{
    private readonly Font _titleFont = UITheme.GetFont(26f, FontStyle.Bold);

    public HeaderPanel()
    {
        DoubleBuffered = true;
        Height = 64;
        Dock = DockStyle.Top;
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _titleFont.Dispose();
        }
        base.Dispose(disposing);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        Graphics g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;

        using (var brush = new LinearGradientBrush(ClientRectangle, Color.FromArgb(20, 18, 28), Color.FromArgb(12, 12, 20), LinearGradientMode.Vertical))
        {
            g.FillRectangle(brush, ClientRectangle);
        }

        using (var lineBrush = new SolidBrush(UITheme.AccentOrange))
        {
            g.FillRectangle(lineBrush, 0, Height - 3, Width, 3);
        }

        using SolidBrush brushOrange = new SolidBrush(UITheme.AccentOrange);
        using SolidBrush brushWhite = new SolidBrush(UITheme.TextWhite);

        g.DrawString("CASE", _titleFont, brushOrange, 20f, 12f);
        float w = g.MeasureString("CASE", _titleFont).Width;
        g.DrawString(" BATTLE HELPER", _titleFont, brushWhite, 20f + w - 6f, 12f);
    }
}
