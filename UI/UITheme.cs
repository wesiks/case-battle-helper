using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;

namespace CaseBattleHelper.UI;

public static class UITheme
{
    public static readonly Color BgDark = Color.FromArgb(12, 12, 20);
    public static readonly Color PanelDark = Color.FromArgb(18, 18, 28);
    public static readonly Color InputDark = Color.FromArgb(24, 22, 36);
    public static readonly Color BorderDark = Color.FromArgb(50, 44, 68);
    public static readonly Color TextWhite = Color.FromArgb(245, 242, 248);
    public static readonly Color TextMuted = Color.FromArgb(176, 168, 192);
    public static readonly Color TextDim = Color.FromArgb(112, 104, 132);
    public static readonly Color AccentOrange = Color.FromArgb(255, 140, 0);
    public static readonly Color AccentDarkOrange = Color.FromArgb(192, 104, 0);
    public static readonly Color AccentLightOrange = Color.FromArgb(251, 140, 43);
    public static readonly Color AccentGold = Color.FromArgb(255, 176, 64);

    public static readonly (double Limit, Color Fill, Color Outline, Color Price, string Name, string Label)[] PriceTiers =
    {
        (50.0, Color.FromArgb(20, 22, 34), Color.FromArgb(58, 68, 88), Color.FromArgb(154, 166, 186), "trash", "<50₽"),
        (200.0, Color.FromArgb(18, 26, 24), Color.FromArgb(63, 112, 84), Color.FromArgb(125, 212, 164), "cheap", "50–200₽"),
        (500.0, Color.FromArgb(22, 20, 38), Color.FromArgb(111, 82, 168), Color.FromArgb(200, 160, 255), "mid", "200–500₽"),
        (1500.0, Color.FromArgb(28, 20, 32), Color.FromArgb(168, 85, 112), Color.FromArgb(255, 154, 184), "good", "500–1500₽"),
        (5000.0, Color.FromArgb(36, 20, 16), Color.FromArgb(212, 112, 48), Color.FromArgb(255, 160, 80), "fat", "1500–5000₽"),
        (1000000000.0, Color.FromArgb(42, 26, 12), Color.FromArgb(232, 144, 24), Color.FromArgb(255, 200, 64), "god", "5000₽+")
    };

    public static readonly Dictionary<string, (Color Bg, Color Fg, Color Bar)> StateColors = new()
    {
        ["COLD"] = (Color.FromArgb(18, 18, 30), Color.FromArgb(154, 164, 191), Color.FromArgb(93, 103, 134)),
        ["WARM"] = (Color.FromArgb(28, 22, 24), Color.FromArgb(255, 192, 112), Color.FromArgb(224, 136, 48)),
        ["HOT"]  = (Color.FromArgb(36, 20, 16), Color.FromArgb(255, 160, 64), Color.FromArgb(255, 140, 0)),
        ["FIRE"] = (Color.FromArgb(44, 20, 12), Color.FromArgb(255, 208, 96), Color.FromArgb(251, 140, 43))
    };

    public static Font GetFont(float size, FontStyle style = FontStyle.Regular)
    {
        string[] candidates = { "Bahnschrift", "Cascadia Code", "Segoe UI Variable Display", "Segoe UI" };
        foreach (var name in candidates)
        {
            try
            {
                return new Font(name, size, style);
            }
            catch
            {
            }
        }
        return new Font(FontFamily.GenericSansSerif, size, style);
    }

    public static Font GetMonoFont(float size, FontStyle style = FontStyle.Regular)
    {
        string[] candidates = { "Cascadia Mono", "Consolas", "Bahnschrift" };
        foreach (var name in candidates)
        {
            try
            {
                return new Font(name, size, style);
            }
            catch
            {
            }
        }
        return new Font(FontFamily.GenericMonospace, size, style);
    }

    public static (Color Fill, Color Outline, Color Price, string Name) GetTier(double price)
    {
        foreach (var tier in PriceTiers)
        {
            if (price < tier.Limit)
            {
                return (tier.Fill, tier.Outline, tier.Price, tier.Name);
            }
        }
        var last = PriceTiers[^1];
        return (last.Fill, last.Outline, last.Price, last.Name);
    }

    public static void FillRoundedRectangle(Graphics g, Brush brush, Rectangle bounds, int radius)
    {
        using GraphicsPath path = CreateRoundedRectangle(bounds, radius);
        g.FillPath(brush, path);
    }

    public static void DrawRoundedRectangle(Graphics g, Pen pen, Rectangle bounds, int radius)
    {
        using GraphicsPath path = CreateRoundedRectangle(bounds, radius);
        g.DrawPath(pen, path);
    }

    public static GraphicsPath CreateRoundedRectangle(Rectangle bounds, int radius)
    {
        var path = new GraphicsPath();
        if (bounds.Width <= 0 || bounds.Height <= 0)
            return path;

        int diameter = Math.Min(radius * 2, Math.Min(bounds.Width, bounds.Height));
        if (diameter <= 0)
        {
            path.AddRectangle(bounds);
            return path;
        }

        path.AddArc(bounds.X, bounds.Y, diameter, diameter, 180f, 90f);
        path.AddArc(bounds.Right - diameter, bounds.Y, diameter, diameter, 270f, 90f);
        path.AddArc(bounds.Right - diameter, bounds.Bottom - diameter, diameter, diameter, 0f, 90f);
        path.AddArc(bounds.X, bounds.Bottom - diameter, diameter, diameter, 90f, 90f);
        path.CloseFigure();
        return path;
    }
}
