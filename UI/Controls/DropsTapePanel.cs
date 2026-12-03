using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Linq;
using System.Windows.Forms;
using CaseBattleHelper.Models;

namespace CaseBattleHelper.UI.Controls;

public sealed class DropsTapePanel : Panel
{
    private const int CardWidth = 138;
    private const int CardHeight = 176;
    private const int CardImageSize = 68;

    private readonly List<DropItem> _items = new();
    private readonly ConcurrentDictionary<string, Image> _imageCache;
    private readonly Font _nameFont = UITheme.GetFont(8f);
    private readonly Font _priceFont = UITheme.GetFont(12f, FontStyle.Bold);
    private readonly Font _multFont = UITheme.GetFont(7f, FontStyle.Bold);
    private int _visibleSlots = 8;

    public int VisibleSlots => _visibleSlots;

    public DropsTapePanel(ConcurrentDictionary<string, Image> imageCache)
    {
        _imageCache = imageCache;
        DoubleBuffered = true;
        BackColor = Color.Transparent;
        Height = 200;
        Resize += (_, _) => Invalidate();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _nameFont.Dispose();
            _priceFont.Dispose();
            _multFont.Dispose();
        }
        base.Dispose(disposing);
    }

    public void UpdateItems(IEnumerable<DropItem> items)
    {
        _items.Clear();
        _items.AddRange(items.Take(14));
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        Graphics g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.InterpolationMode = InterpolationMode.HighQualityBilinear;
        g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;

        g.Clear(UITheme.PanelDark);

        _visibleSlots = Math.Max(4, Math.Min(14, (Width - 10) / 148));

        for (int i = 0; i < _visibleSlots && i < _items.Count; i++)
        {
            var item = _items[i];
            var tier = UITheme.GetTier(item.Price);

            int x = 10 + i * 148;
            int y = 8;
            var rect = new Rectangle(x, y, CardWidth, CardHeight);

            using (var brush = new SolidBrush(tier.Fill))
            {
                UITheme.FillRoundedRectangle(g, brush, rect, 8);
            }

            using (var pen = new Pen(tier.Outline, 1.5f))
            {
                UITheme.DrawRoundedRectangle(g, pen, rect, 8);
            }

            using (var barBrush = new SolidBrush(tier.Price))
            {
                g.FillRectangle(barBrush, x, y + 10, 3, 156);
            }

            if (!string.IsNullOrEmpty(item.Image) && _imageCache.TryGetValue(item.Image, out var img))
            {
                int imgX = x + 35;
                int imgY = y + 16;
                g.DrawImage(img, imgX, imgY, CardImageSize, CardImageSize);
            }

            string displayName = item.Name.Length <= 34 ? item.Name : item.Name.Substring(0, 32) + "…";
            using (var textBrush = new SolidBrush(UITheme.TextWhite))
            {
                var layoutRect = new RectangleF(x + 10, y + 100, 120f, 38f);
                g.DrawString(displayName, _nameFont, textBrush, layoutRect);
            }

            using (var priceBrush = new SolidBrush(tier.Price))
            {
                string priceText = $"{item.Price:0}₽";
                float priceWidth = g.MeasureString(priceText, _priceFont).Width;
                g.DrawString(priceText, _priceFont, priceBrush, x + (CardWidth - priceWidth) / 2f, y + 142);
            }

            if (item.Multiplier >= 3.0)
            {
                string multText = $"×{item.Multiplier:0.0}";
                using SolidBrush multBrush = new SolidBrush(UITheme.AccentOrange);
                g.DrawString(multText, _multFont, multBrush, x + CardWidth - 36, y + 10);
            }
        }
    }
}
