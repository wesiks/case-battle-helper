using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Net.Http;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows.Forms;
using CaseBattleHelper.Core;
using CaseBattleHelper.Models;
using CaseBattleHelper.Protection;
using CaseBattleHelper.UI.Controls;

namespace CaseBattleHelper.UI;

public sealed class MainForm : Form
{
    private const int MaxLogLines = 140;
    private const int MaxCachedImages = 256;

    private readonly DropAnalyzer _analyzer;
    private readonly ConcurrentQueue<(string Kind, object Payload)> _eventQueue = new();
    private readonly ConcurrentDictionary<string, Image> _imageCache = new();
    private readonly Queue<string> _imageCacheOrder = new();
    private readonly LinkedList<DropItem> _recentDrops = new();
    private readonly HashSet<string> _pendingDownloads = new();
    private readonly object _downloadLock = new();

    private readonly HttpClient _httpClient = new() { Timeout = TimeSpan.FromSeconds(3.0) };

    private readonly DropsTapePanel _tapePanel;
    private readonly Label _slotsCountLabel;
    private readonly RichTextBox _logBox;
    private readonly Label _statusLabel;
    private readonly Label _licenseLabel;
    private readonly Panel _licenseBar;

    private readonly Label _scoreNumberLabel;
    private readonly Label _scoreLevelLabel;
    private readonly Label _recommendationLabel;
    private readonly Label _statsLabel;
    private readonly Label _metricsLabel;
    private readonly DoubleBufferedPanel _scoreContainer;
    private readonly ScoreGaugePanel _gaugePanel;

    private readonly System.Windows.Forms.Timer _uiUpdateTimer;
    private readonly System.Windows.Forms.Timer _licenseCheckTimer;

    public MainForm(DropAnalyzer analyzer)
    {
        DoubleBuffered = true;
        _analyzer = analyzer;

        Text = "Case Battle Helper";
        BackColor = UITheme.BgDark;
        ForeColor = UITheme.TextWhite;
        ClientSize = new Size(1240, 780);
        MinimumSize = new Size(980, 660);
        StartPosition = FormStartPosition.CenterScreen;
        Font = UITheme.GetFont(9f);

        SetAppIcon();

        _httpClient.DefaultRequestHeaders.TryAddWithoutValidation("User-Agent", VaultConfig.UserAgent);
        _httpClient.DefaultRequestHeaders.TryAddWithoutValidation("Referer", VaultConfig.TargetSiteUrl);
        _httpClient.DefaultRequestHeaders.TryAddWithoutValidation("Origin", VaultConfig.TargetOrigin);
        _httpClient.DefaultRequestHeaders.TryAddWithoutValidation("Accept", "image/*,*/*;q=0.8");

        var header = new HeaderPanel();

        _licenseBar = new Panel
        {
            Dock = DockStyle.Top,
            Height = 36,
            BackColor = UITheme.BgDark
        };

        _statusLabel = new Label
        {
            ForeColor = UITheme.AccentLightOrange,
            AutoSize = true,
            BackColor = UITheme.BgDark,
            Font = UITheme.GetFont(9f)
        };

        _licenseLabel = new Label
        {
            Text = LicenseManager.GetStatusText(),
            ForeColor = UITheme.AccentGold,
            AutoSize = true,
            BackColor = UITheme.BgDark,
            Font = UITheme.GetFont(9f)
        };

        _licenseBar.Controls.Add(_licenseLabel);
        _licenseBar.Controls.Add(_statusLabel);
        _licenseBar.Resize += (_, _) => UpdateLicenseBarLayout();

        var legendPanel = new FlowLayoutPanel
        {
            Dock = DockStyle.Top,
            Height = 34,
            BackColor = UITheme.BgDark,
            Padding = new Padding(18, 4, 18, 4),
            WrapContents = false
        };

        foreach (var tier in UITheme.PriceTiers)
        {
            var badge = new Label
            {
                Text = "  " + tier.Label + "  ",
                ForeColor = tier.Price,
                BackColor = tier.Fill,
                Font = UITheme.GetFont(8f, FontStyle.Bold),
                AutoSize = true,
                Margin = new Padding(0, 2, 8, 2),
                Padding = new Padding(2)
            };
            badge.Paint += (_, pe) =>
            {
                using var pen = new Pen(tier.Outline);
                pe.Graphics.DrawRectangle(pen, 0, 0, badge.Width - 1, badge.Height - 1);
            };
            legendPanel.Controls.Add(badge);
        }

        var mainContentPanel = new DoubleBufferedPanel
        {
            Dock = DockStyle.Fill,
            BackColor = UITheme.BgDark,
            Padding = new Padding(18, 8, 18, 14)
        };

        var rightColumn = new DoubleBufferedPanel
        {
            Dock = DockStyle.Right,
            Width = 320,
            BackColor = UITheme.PanelDark,
            Padding = new Padding(0)
        };
        rightColumn.Paint += (_, pe) =>
        {
            pe.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using var brush = new SolidBrush(rightColumn.BackColor);
            pe.Graphics.FillRectangle(brush, rightColumn.ClientRectangle);
            using var pen = new Pen(UITheme.BorderDark, 1f);
            UITheme.DrawRoundedRectangle(pe.Graphics, pen, new Rectangle(0, 0, rightColumn.Width - 1, rightColumn.Height - 1), 10);
        };

        var coldTheme = UITheme.StateColors["COLD"];
        _scoreContainer = new DoubleBufferedPanel
        {
            Location = new Point(14, 14),
            Size = new Size(292, 220),
            BackColor = coldTheme.Bg,
            Padding = new Padding(14)
        };
        _scoreContainer.Paint += (_, pe) =>
        {
            pe.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using var pen = new Pen(UITheme.AccentDarkOrange, 1.5f);
            UITheme.DrawRoundedRectangle(pe.Graphics, pen, new Rectangle(1, 1, _scoreContainer.Width - 3, _scoreContainer.Height - 3), 10);
        };

        var scoreTitle = new Label
        {
            Text = "SCORE",
            ForeColor = UITheme.TextDim,
            Font = UITheme.GetFont(9f, FontStyle.Bold),
            AutoSize = true,
            Location = new Point(16, 16),
            BackColor = coldTheme.Bg
        };

        _scoreNumberLabel = new Label
        {
            Text = "—",
            ForeColor = coldTheme.Fg,
            Font = UITheme.GetFont(48f, FontStyle.Bold),
            AutoSize = true,
            Location = new Point(14, 36),
            BackColor = coldTheme.Bg
        };

        _scoreLevelLabel = new Label
        {
            Text = "COLD",
            ForeColor = coldTheme.Fg,
            Font = UITheme.GetFont(18f, FontStyle.Bold),
            AutoSize = true,
            Location = new Point(16, 108),
            BackColor = coldTheme.Bg
        };

        _gaugePanel = new ScoreGaugePanel
        {
            Location = new Point(16, 148),
            Size = new Size(260, 12),
            BackColor = coldTheme.Bg
        };

        _recommendationLabel = new Label
        {
            Text = "Ждём ленту case-battle…",
            ForeColor = UITheme.TextMuted,
            Font = UITheme.GetFont(10f),
            AutoSize = false,
            Size = new Size(260, 44),
            Location = new Point(16, 166),
            BackColor = coldTheme.Bg
        };

        _scoreContainer.Controls.AddRange(new Control[] { scoreTitle, _scoreNumberLabel, _scoreLevelLabel, _gaugePanel, _recommendationLabel });

        _statsLabel = new Label
        {
            ForeColor = UITheme.TextMuted,
            Font = UITheme.GetFont(9f),
            AutoSize = false,
            Size = new Size(280, 78),
            Location = new Point(16, 246),
            BackColor = UITheme.PanelDark
        };

        _metricsLabel = new Label
        {
            ForeColor = UITheme.TextDim,
            Font = UITheme.GetMonoFont(8.5f),
            AutoSize = false,
            Size = new Size(280, 90),
            Location = new Point(16, 330),
            BackColor = UITheme.PanelDark
        };

        rightColumn.Controls.AddRange(new Control[] { _scoreContainer, _statsLabel, _metricsLabel });

        var centerPanel = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = UITheme.BgDark,
            Padding = new Padding(0, 0, 14, 0)
        };

        var tapeContainer = new DoubleBufferedPanel
        {
            Dock = DockStyle.Top,
            Height = 232,
            BackColor = UITheme.PanelDark
        };
        tapeContainer.Paint += (_, pe) =>
        {
            pe.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using var brush = new SolidBrush(tapeContainer.BackColor);
            pe.Graphics.FillRectangle(brush, tapeContainer.ClientRectangle);
            using var pen = new Pen(UITheme.BorderDark);
            UITheme.DrawRoundedRectangle(pe.Graphics, pen, new Rectangle(0, 0, tapeContainer.Width - 1, tapeContainer.Height - 1), 10);
        };

        var tapeHeader = new Panel
        {
            Dock = DockStyle.Top,
            Height = 32,
            BackColor = UITheme.PanelDark,
            Padding = new Padding(14, 8, 14, 0)
        };

        var liveLabel = new Label
        {
            Text = "● LIVE",
            ForeColor = UITheme.AccentLightOrange,
            Font = UITheme.GetFont(9f, FontStyle.Bold),
            AutoSize = true,
            Dock = DockStyle.Left,
            BackColor = UITheme.PanelDark
        };

        _slotsCountLabel = new Label
        {
            Text = "",
            ForeColor = UITheme.TextDim,
            Font = UITheme.GetFont(8f),
            AutoSize = true,
            Dock = DockStyle.Right,
            BackColor = UITheme.PanelDark
        };

        tapeHeader.Controls.Add(_slotsCountLabel);
        tapeHeader.Controls.Add(liveLabel);

        _tapePanel = new DropsTapePanel(_imageCache) { Dock = DockStyle.Fill };
        tapeContainer.Controls.Add(_tapePanel);
        tapeContainer.Controls.Add(tapeHeader);

        var activityHeader = new Label
        {
            Text = "ACTIVITY",
            ForeColor = UITheme.TextDim,
            Font = UITheme.GetFont(9f, FontStyle.Bold),
            Dock = DockStyle.Top,
            Height = 24,
            BackColor = UITheme.BgDark,
            Padding = new Padding(2, 6, 0, 0)
        };

        var logContainer = new DoubleBufferedPanel
        {
            Dock = DockStyle.Fill,
            BackColor = UITheme.PanelDark,
            Padding = new Padding(2)
        };
        logContainer.Paint += (_, pe) =>
        {
            pe.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using var brush = new SolidBrush(logContainer.BackColor);
            pe.Graphics.FillRectangle(brush, logContainer.ClientRectangle);
            using var pen = new Pen(UITheme.BorderDark);
            UITheme.DrawRoundedRectangle(pe.Graphics, pen, new Rectangle(0, 0, logContainer.Width - 1, logContainer.Height - 1), 10);
        };

        _logBox = new RichTextBox
        {
            Dock = DockStyle.Fill,
            ReadOnly = true,
            BorderStyle = BorderStyle.None,
            BackColor = UITheme.PanelDark,
            ForeColor = UITheme.TextMuted,
            Font = UITheme.GetMonoFont(9f),
            DetectUrls = false,
            HideSelection = true,
            MaxLength = 0,
            ScrollBars = RichTextBoxScrollBars.Vertical
        };

        logContainer.Controls.Add(_logBox);
        centerPanel.Controls.Add(logContainer);
        centerPanel.Controls.Add(activityHeader);
        centerPanel.Controls.Add(tapeContainer);

        mainContentPanel.Controls.Add(centerPanel);
        mainContentPanel.Controls.Add(rightColumn);

        Controls.Add(mainContentPanel);
        Controls.Add(legendPanel);
        Controls.Add(_licenseBar);
        Controls.Add(header);

        _uiUpdateTimer = new System.Windows.Forms.Timer { Interval = 35 };
        _uiUpdateTimer.Tick += (_, _) => ProcessEventQueue();
        _uiUpdateTimer.Start();

        _licenseCheckTimer = new System.Windows.Forms.Timer { Interval = 30000 };
        _licenseCheckTimer.Tick += (_, _) =>
        {
            try
            {
                _licenseLabel.Text = LicenseManager.GetStatusText();
                UpdateLicenseBarLayout();
            }
            catch
            {
            }
        };
        _licenseCheckTimer.Start();

        FormClosed += (_, _) =>
        {
            _uiUpdateTimer.Stop();
            _uiUpdateTimer.Dispose();
            _licenseCheckTimer.Stop();
            _licenseCheckTimer.Dispose();
            _httpClient.Dispose();

            foreach (var img in _imageCache.Values)
            {
                img.Dispose();
            }
            _imageCache.Clear();
            _imageCacheOrder.Clear();
        };

        Shown += (_, _) => BeginInvoke(UpdateLicenseBarLayout);
    }

    private void SetAppIcon()
    {
        try
        {
            Icon? icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
            if (icon != null)
            {
                Icon = icon;
                return;
            }
        }
        catch
        {
        }

        try
        {
            string path = Path.Combine(AppContext.BaseDirectory, "favicon.ico");
            if (!File.Exists(path))
            {
                path = Path.Combine(AppContext.BaseDirectory, "Resources", "favicon.ico");
            }
            if (File.Exists(path))
            {
                Icon = new Icon(path);
            }
        }
        catch
        {
        }
    }

    private void UpdateLicenseBarLayout()
    {
        if (_licenseBar != null && _statusLabel != null && _licenseLabel != null)
        {
            _licenseLabel.Location = new Point(22, 8);
            int x = Math.Max(200, _licenseBar.ClientSize.Width - _statusLabel.Width - 22);
            _statusLabel.Location = new Point(x, 8);
        }
    }

    public void OnDrop(DropItem item) => _eventQueue.Enqueue(("drop", item));
    public void OnStatus(string text) => _eventQueue.Enqueue(("status", text));
    public void OnLog(string message) => _eventQueue.Enqueue(("log", message));

    private void ProcessEventQueue()
    {
        var newDrops = new List<DropItem>();
        while (_eventQueue.TryDequeue(out var ev))
        {
            if (ev.Kind == "drop" && ev.Payload is DropItem d)
            {
                newDrops.Add(d);
            }
            else if (ev.Kind == "status" && ev.Payload is string s)
            {
                _statusLabel.Text = s.Length > 100 ? s.Substring(0, 100) : s;
                UpdateLicenseBarLayout();
            }
            else if (ev.Kind == "log" && ev.Payload is string m)
            {
                AppendLog(m + "\n", UITheme.TextMuted);
            }
        }

        if (newDrops.Count == 0) return;

        SignalResult? latestSignal = null;
        foreach (var drop in newDrops)
        {
            latestSignal = _analyzer.ProcessDrop(drop);
            _recentDrops.AddFirst(drop);
            QueueImageDownload(drop.Image);
            AppendDropLog(drop, latestSignal);
        }

        while (_recentDrops.Count > 14)
        {
            _recentDrops.RemoveLast();
        }

        _tapePanel.UpdateItems(_recentDrops);

        if (latestSignal != null)
        {
            UpdateScoreUi(latestSignal);
        }

        _slotsCountLabel.Text = $"slots {_tapePanel.VisibleSlots}  ·  +{newDrops.Count}  ·  icons live";
    }

    private void QueueImageDownload(string url)
    {
        if (string.IsNullOrEmpty(url) || _imageCache.ContainsKey(url))
            return;

        lock (_downloadLock)
        {
            if (!_pendingDownloads.Add(url))
                return;
        }

        Task.Run(async () =>
        {
            try
            {
                Image? thumb = null;
                foreach (string candidate in DropItem.GetCandidateImageUrls(url))
                {
                    try
                    {
                        using var resp = await _httpClient.GetAsync(candidate);
                        if (!resp.IsSuccessStatusCode)
                            continue;

                        string type = resp.Content.Headers.ContentType?.MediaType ?? "";
                        if (type.Length > 0 && !type.StartsWith("image/", StringComparison.OrdinalIgnoreCase))
                            continue;

                        byte[] bytes = await resp.Content.ReadAsByteArrayAsync();
                        if (bytes.Length <= 200)
                            continue;

                        await using var ms = new MemoryStream(bytes);
                        using var original = Image.FromStream(ms);
                        thumb = ResizeImage(original, 68);
                        break;
                    }
                    catch
                    {
                        thumb?.Dispose();
                        thumb = null;
                    }
                }

                if (thumb != null)
                {
                    if (IsHandleCreated && !IsDisposed)
                    {
                        try
                        {
                            BeginInvoke(() => CacheAndRefreshImage(url, thumb));
                        }
                        catch
                        {
                            thumb.Dispose();
                        }
                    }
                    else
                    {
                        thumb.Dispose();
                    }
                }
            }
            catch
            {
            }
            finally
            {
                lock (_downloadLock)
                {
                    _pendingDownloads.Remove(url);
                }
            }
        });
    }

    private void CacheAndRefreshImage(string url, Image thumb)
    {
        if (IsDisposed)
        {
            thumb.Dispose();
            return;
        }

        if (_imageCache.TryAdd(url, thumb))
        {
            _imageCacheOrder.Enqueue(url);
            EvictStaleImages();
        }
        else
        {
            thumb.Dispose();
        }

        _tapePanel.Invalidate();
    }

    private void EvictStaleImages()
    {
        if (_imageCache.Count <= MaxCachedImages)
            return;

        var activeUrls = new HashSet<string>(StringComparer.Ordinal);
        foreach (var drop in _recentDrops)
        {
            if (!string.IsNullOrEmpty(drop.Image))
            {
                activeUrls.Add(drop.Image);
            }
        }

        int attempts = _imageCacheOrder.Count;
        while (_imageCache.Count > MaxCachedImages && attempts-- > 0 && _imageCacheOrder.TryDequeue(out string? oldest))
        {
            if (activeUrls.Contains(oldest))
            {
                _imageCacheOrder.Enqueue(oldest);
                continue;
            }

            if (_imageCache.TryRemove(oldest, out Image? removed))
            {
                removed.Dispose();
            }
        }
    }

    private static Image ResizeImage(Image image, int size)
    {
        var bmp = new Bitmap(size, size, PixelFormat.Format32bppArgb);
        using var g = Graphics.FromImage(bmp);
        g.Clear(Color.Transparent);
        g.InterpolationMode = InterpolationMode.HighQualityBilinear;
        float ratio = Math.Min((float)size / image.Width, (float)size / image.Height);
        int w = (int)(image.Width * ratio);
        int h = (int)(image.Height * ratio);
        g.DrawImage(image, (size - w) / 2, (size - h) / 2, w, h);
        return bmp;
    }

    private void UpdateScoreUi(SignalResult signal)
    {
        var theme = UITheme.StateColors.GetValueOrDefault(signal.Level, UITheme.StateColors["COLD"]);

        _scoreContainer.BackColor = theme.Bg;
        foreach (Control c in _scoreContainer.Controls)
        {
            c.BackColor = theme.Bg;
        }

        _scoreNumberLabel.ForeColor = theme.Fg;
        _scoreLevelLabel.ForeColor = theme.Fg;
        _recommendationLabel.ForeColor = theme.Fg;

        _scoreNumberLabel.Text = $"{signal.Score:0}";
        _scoreLevelLabel.Text = signal.Level;
        _recommendationLabel.Text = signal.Title;
        _statsLabel.Text = signal.Detail;

        _gaugePanel.UpdateScore(signal.Score, theme.Bar);

        var metrics = _analyzer.GetMetrics();
        _metricsLabel.Text =
            $"window n={metrics["n"]:0}   avg {metrics["avg_price"]:0}₽\n" +
            $"momentum ×{metrics["momentum"]:0.00}   ×3+ {metrics["high_mult_share"] * 100.0:0}%\n" +
            $"fat {metrics["fat_share"] * 100.0:0}%   кейсы {metrics["case_open_rate"] * 100.0:0}%\n" +
            $"темп ~{_analyzer.GetDropsPerMinute():0}/мин   total {_analyzer.TotalDropsAnalyzed}";
    }

    private void AppendDropLog(DropItem drop, SignalResult signal)
    {
        var tier = UITheme.GetTier(drop.Price);
        string mult = drop.Multiplier > 0.0 ? $" ×{drop.Multiplier:0.0}" : "";
        string caseTitle = string.IsNullOrEmpty(drop.CaseTitle) ? "" : $" [{drop.CaseTitle}]";
        string skinName = drop.Name.Length > 48 ? drop.Name.Substring(0, 48) : drop.Name;

        string line = $"{drop.Price,7:0}₽{mult}  [{signal.Score,3:0}]  {skinName}{caseTitle}\n";
        AppendLog(line, tier.Price);
    }

    [DllImport("user32.dll", EntryPoint = "SendMessage")]
    private static extern nint SendMessage(nint hWnd, int msg, nint wParam, nint lParam);

    private void AppendLog(string text, Color color)
    {
        if (!_logBox.IsHandleCreated) return;

        SendMessage(_logBox.Handle, 11, IntPtr.Zero, IntPtr.Zero);
        try
        {
            _logBox.SelectionStart = _logBox.TextLength;
            _logBox.SelectionLength = 0;
            _logBox.SelectionColor = color;
            _logBox.AppendText(text);
            _logBox.SelectionLength = 0;

            TrimLog();
        }
        finally
        {
            SendMessage(_logBox.Handle, 11, 1, IntPtr.Zero);
            _logBox.Invalidate();
        }

        _logBox.ScrollToCaret();
    }

    private void TrimLog()
    {
        int lines = _logBox.GetLineFromCharIndex(_logBox.TextLength) + 1;
        if (lines > MaxLogLines)
        {
            int charIndex = _logBox.GetFirstCharIndexFromLine(lines - MaxLogLines);
            if (charIndex > 0)
            {
                bool readOnly = _logBox.ReadOnly;
                _logBox.ReadOnly = false;
                try
                {
                    _logBox.Select(0, charIndex);
                    _logBox.SelectedText = "";
                }
                finally
                {
                    _logBox.ReadOnly = readOnly;
                }
                _logBox.SelectionStart = _logBox.TextLength;
                _logBox.SelectionLength = 0;
            }
        }
    }
}
