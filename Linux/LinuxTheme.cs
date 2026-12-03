using System.Collections.Generic;
using Avalonia.Media;

namespace CaseBattleHelper.Linux;

public static class LinuxTheme
{
    public static readonly FontFamily UiFont = new("Inter, Segoe UI, Noto Sans, Ubuntu, DejaVu Sans, sans-serif");
    public static readonly FontFamily MonoFont = new("JetBrains Mono, Cascadia Mono, Consolas, Liberation Mono, DejaVu Sans Mono, monospace");

    public static readonly ISolidColorBrush BgDark = Brush(12, 12, 20);
    public static readonly ISolidColorBrush HeaderTop = Brush(20, 18, 28);
    public static readonly ISolidColorBrush PanelDark = Brush(18, 18, 28);
    public static readonly ISolidColorBrush BorderDark = Brush(50, 44, 68);
    public static readonly ISolidColorBrush GaugeBg = Brush(10, 10, 20);
    public static readonly ISolidColorBrush TextWhite = Brush(245, 242, 248);
    public static readonly ISolidColorBrush TextMuted = Brush(176, 168, 192);
    public static readonly ISolidColorBrush TextDim = Brush(112, 104, 132);
    public static readonly ISolidColorBrush AccentOrange = Brush(255, 140, 0);
    public static readonly ISolidColorBrush AccentDarkOrange = Brush(192, 104, 0);
    public static readonly ISolidColorBrush AccentLightOrange = Brush(251, 140, 43);
    public static readonly ISolidColorBrush AccentGold = Brush(255, 176, 64);

    public static readonly (double Limit, ISolidColorBrush Fill, ISolidColorBrush Outline, ISolidColorBrush Price, string Name, string Label)[] PriceTiers =
    {
        (50.0, Brush(20, 22, 34), Brush(58, 68, 88), Brush(154, 166, 186), "trash", "<50₽"),
        (200.0, Brush(18, 26, 24), Brush(63, 112, 84), Brush(125, 212, 164), "cheap", "50–200₽"),
        (500.0, Brush(22, 20, 38), Brush(111, 82, 168), Brush(200, 160, 255), "mid", "200–500₽"),
        (1500.0, Brush(28, 20, 32), Brush(168, 85, 112), Brush(255, 154, 184), "good", "500–1500₽"),
        (5000.0, Brush(36, 20, 16), Brush(212, 112, 48), Brush(255, 160, 80), "fat", "1500–5000₽"),
        (1000000000.0, Brush(42, 26, 12), Brush(232, 144, 24), Brush(255, 200, 64), "god", "5000₽+")
    };

    public static readonly Dictionary<string, (ISolidColorBrush Bg, ISolidColorBrush Fg, ISolidColorBrush Bar)> StateColors = new()
    {
        ["COLD"] = (Brush(18, 18, 30), Brush(154, 164, 191), Brush(93, 103, 134)),
        ["WARM"] = (Brush(28, 22, 24), Brush(255, 192, 112), Brush(224, 136, 48)),
        ["HOT"] = (Brush(36, 20, 16), Brush(255, 160, 64), Brush(255, 140, 0)),
        ["FIRE"] = (Brush(44, 20, 12), Brush(255, 208, 96), Brush(251, 140, 43))
    };

    public static (ISolidColorBrush Fill, ISolidColorBrush Outline, ISolidColorBrush Price, string Name) GetTier(double price)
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

    private static ISolidColorBrush Brush(byte r, byte g, byte b)
    {
        return new SolidColorBrush(Color.FromRgb(r, g, b));
    }
}
