using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Net.Http;
using System.Reflection;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using CaseBattleHelper.Core;
using CaseBattleHelper.Models;
using CaseBattleHelper.Protection;

namespace CaseBattleHelper.Linux;

public sealed class MainWindow : Window
{
    private const int MaxLogLines = 140;
    private const int MaxCachedImages = 256;

    private readonly DropAnalyzer _analyzer;
    private readonly ConcurrentQueue<(string Kind, object Payload)> _eventQueue = new();
    private readonly Dictionary<string, Bitmap> _imageCache = new(StringComparer.Ordinal);
    private readonly Queue<string> _imageCacheOrder = new();
    private readonly LinkedList<DropItem> _recentDrops = new();
    private readonly HashSet<string> _pendingDownloads = new(StringComparer.Ordinal);
    private readonly object _downloadLock = new();
    private readonly HttpClient _httpClient = new() { Timeout = TimeSpan.FromSeconds(3.0) };

    private readonly TextBlock _statusText;
    private readonly TextBlock _licenseText;
    private readonly TextBlock _slotsCountText;
    private readonly StackPanel _tapeRow;
    private readonly StackPanel _logPanel;
    private readonly ScrollViewer _logScroll;

    private readonly Border _scoreCard;
    private readonly TextBlock _scoreNumberText;
    private readonly TextBlock _scoreLevelText;
    private readonly TextBlock _recommendationText;
    private readonly Border _gaugeTrack;
    private readonly Border _gaugeFill;
    private readonly TextBlock _statsText;
    private readonly TextBlock _metricsText;

    private readonly DispatcherTimer _uiUpdateTimer;
    private readonly DispatcherTimer _licenseCheckTimer;
    private int _visibleSlots = 6;
    private double _lastScore = 32.0;
    private bool _isClosed;

    public MainWindow(DropAnalyzer analyzer)
    {
        _analyzer = analyzer;

        Title = "Case Battle Helper";
        Width = 1240;
        Height = 780;
        MinWidth = 980;
        MinHeight = 660;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        Background = LinuxTheme.BgDark;
        Foreground = LinuxTheme.TextWhite;
        FontFamily = LinuxTheme.UiFont;
        FontSize = 12;

        SetWindowIcon();

        _httpClient.DefaultRequestHeaders.TryAddWithoutValidation("User-Agent", VaultConfig.UserAgent);
        _httpClient.DefaultRequestHeaders.TryAddWithoutValidation("Referer", VaultConfig.TargetSiteUrl);
        _httpClient.DefaultRequestHeaders.TryAddWithoutValidation("Origin", VaultConfig.TargetOrigin);
        _httpClient.DefaultRequestHeaders.TryAddWithoutValidation("Accept", "image/*,*/*;q=0.8");

        var root = new DockPanel { Background = LinuxTheme.BgDark };

        var headerBorder = new Border
        {
            Height = 64,
            BorderBrush = LinuxTheme.AccentOrange,
            BorderThickness = new Thickness(0, 0, 0, 3),
            Background = new LinearGradientBrush
            {
                StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative),
                EndPoint = new RelativePoint(0, 1, RelativeUnit.Relative),
                GradientStops =
                {
                    new GradientStop(Color.FromRgb(20, 18, 28), 0),
                    new GradientStop(Color.FromRgb(12, 12, 20), 1)
                }
            },
            Padding = new Thickness(20, 10)
        };
        var titleRow = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            VerticalAlignment = VerticalAlignment.Center
        };
        titleRow.Children.Add(new TextBlock
        {
            Text = "CASE",
            Foreground = LinuxTheme.AccentOrange,
            FontSize = 32,
            FontWeight = FontWeight.Bold
        });
        titleRow.Children.Add(new TextBlock
        {
            Text = " BATTLE HELPER",
            Foreground = LinuxTheme.TextWhite,
            FontSize = 32,
            FontWeight = FontWeight.Bold
        });
        headerBorder.Child = titleRow;
        DockPanel.SetDock(headerBorder, Dock.Top);
        root.Children.Add(headerBorder);

        _licenseText = new TextBlock
        {
            Text = LicenseManager.GetStatusText(),
            Foreground = LinuxTheme.AccentGold,
            FontSize = 12,
            VerticalAlignment = VerticalAlignment.Center
        };
        _statusText = new TextBlock
        {
            Text = "Ожидание запуска…",
            Foreground = LinuxTheme.AccentLightOrange,
            FontSize = 12,
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Center
        };
        var statusBar = new Grid
        {
            Height = 36,
            Margin = new Thickness(22, 0, 22, 0)
        };
        statusBar.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Auto));
        statusBar.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));
        Grid.SetColumn(_licenseText, 0);
        Grid.SetColumn(_statusText, 1);
        statusBar.Children.Add(_licenseText);
        statusBar.Children.Add(_statusText);
        DockPanel.SetDock(statusBar, Dock.Top);
        root.Children.Add(statusBar);

        var legendPanel = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 8,
            Margin = new Thickness(18, 4, 18, 6)
        };
        foreach (var tier in LinuxTheme.PriceTiers)
        {
            legendPanel.Children.Add(new Border
            {
                Background = tier.Fill,
                BorderBrush = tier.Outline,
                BorderThickness = new Thickness(1),
                Padding = new Thickness(8, 3),
                Child = new TextBlock
                {
                    Text = tier.Label,
                    Foreground = tier.Price,
                    FontSize = 11,
                    FontWeight = FontWeight.Bold
                }
            });
        }
        DockPanel.SetDock(legendPanel, Dock.Top);
        root.Children.Add(legendPanel);

        var mainGrid = new Grid
        {
            Margin = new Thickness(18, 6, 18, 14)
        };
        mainGrid.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));
        mainGrid.ColumnDefinitions.Add(new ColumnDefinition(14, GridUnitType.Pixel));
        mainGrid.ColumnDefinitions.Add(new ColumnDefinition(320, GridUnitType.Pixel));

        var leftGrid = new Grid();
        leftGrid.RowDefinitions.Add(new RowDefinition(232, GridUnitType.Pixel));
        leftGrid.RowDefinitions.Add(new RowDefinition(28, GridUnitType.Pixel));
        leftGrid.RowDefinitions.Add(new RowDefinition(GridLength.Star));

        var tapeContainer = new Border
        {
            Background = LinuxTheme.PanelDark,
            BorderBrush = LinuxTheme.BorderDark,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(10),
            Padding = new Thickness(12, 8)
        };
        var tapeLayout = new DockPanel();

        var tapeHeader = new Grid { Height = 26 };
        tapeHeader.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Auto));
        tapeHeader.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));
        var liveBadge = new TextBlock
        {
            Text = "● LIVE",
            Foreground = LinuxTheme.AccentLightOrange,
            FontWeight = FontWeight.Bold,
            FontSize = 12,
            VerticalAlignment = VerticalAlignment.Center
        };
        _slotsCountText = new TextBlock
        {
            Text = "",
            Foreground = LinuxTheme.TextDim,
            FontSize = 11,
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Center
        };
        Grid.SetColumn(liveBadge, 0);
        Grid.SetColumn(_slotsCountText, 1);
        tapeHeader.Children.Add(liveBadge);
        tapeHeader.Children.Add(_slotsCountText);
        DockPanel.SetDock(tapeHeader, Dock.Top);
        tapeLayout.Children.Add(tapeHeader);

        _tapeRow = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 10,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 6, 0, 0)
        };
        tapeLayout.Children.Add(_tapeRow);
        tapeContainer.Child = tapeLayout;
        tapeContainer.SizeChanged += (_, _) =>
        {
            int nextSlots = Math.Max(4, Math.Min(14, (int)((tapeContainer.Bounds.Width - 16) / 148)));
            if (nextSlots != _visibleSlots)
            {
                _visibleSlots = nextSlots;
                RenderTape();
            }
        };
        Grid.SetRow(tapeContainer, 0);
        leftGrid.Children.Add(tapeContainer);

        var activityHeader = new TextBlock
        {
            Text = "ACTIVITY",
            Foreground = LinuxTheme.TextDim,
            FontWeight = FontWeight.Bold,
            FontSize = 12,
            VerticalAlignment = VerticalAlignment.Bottom,
            Margin = new Thickness(2, 0, 0, 4)
        };
        Grid.SetRow(activityHeader, 1);
        leftGrid.Children.Add(activityHeader);

        _logPanel = new StackPanel
        {
            Orientation = Orientation.Vertical,
            Spacing = 2,
            Margin = new Thickness(8, 6)
        };
        _logScroll = new ScrollViewer
        {
            Content = _logPanel
        };
        var logContainer = new Border
        {
            Background = LinuxTheme.PanelDark,
            BorderBrush = LinuxTheme.BorderDark,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(10),
            Padding = new Thickness(4),
            Child = _logScroll
        };
        Grid.SetRow(logContainer, 2);
        leftGrid.Children.Add(logContainer);

        Grid.SetColumn(leftGrid, 0);
        mainGrid.Children.Add(leftGrid);

        var coldTheme = LinuxTheme.StateColors["COLD"];
        _scoreNumberText = new TextBlock
        {
            Text = "—",
            Foreground = coldTheme.Fg,
            FontSize = 54,
            FontWeight = FontWeight.Bold,
            Margin = new Thickness(0, 2, 0, 0)
        };
        _scoreLevelText = new TextBlock
        {
            Text = "COLD",
            Foreground = coldTheme.Fg,
            FontSize = 22,
            FontWeight = FontWeight.Bold,
            Margin = new Thickness(0, 2, 0, 6)
        };
        _gaugeFill = new Border
        {
            Height = 8,
            Width = 10,
            HorizontalAlignment = HorizontalAlignment.Left,
            Background = coldTheme.Bar,
            CornerRadius = new CornerRadius(4)
        };
        _gaugeTrack = new Border
        {
            Height = 8,
            Background = LinuxTheme.GaugeBg,
            CornerRadius = new CornerRadius(4),
            Child = _gaugeFill,
            Margin = new Thickness(0, 2, 0, 8)
        };
        _gaugeTrack.SizeChanged += (_, _) => UpdateGaugeWidth(_lastScore);

        _recommendationText = new TextBlock
        {
            Text = "Ждём ленту case-battle…",
            Foreground = LinuxTheme.TextMuted,
            FontSize = 13,
            TextWrapping = TextWrapping.Wrap
        };

        var scoreContent = new StackPanel { Spacing = 2 };
        scoreContent.Children.Add(new TextBlock
        {
            Text = "SCORE",
            Foreground = LinuxTheme.TextDim,
            FontSize = 12,
            FontWeight = FontWeight.Bold
        });
        scoreContent.Children.Add(_scoreNumberText);
        scoreContent.Children.Add(_scoreLevelText);
        scoreContent.Children.Add(_gaugeTrack);
        scoreContent.Children.Add(_recommendationText);

        _scoreCard = new Border
        {
            Background = coldTheme.Bg,
            BorderBrush = LinuxTheme.AccentDarkOrange,
            BorderThickness = new Thickness(1.5),
            CornerRadius = new CornerRadius(10),
            Padding = new Thickness(16, 14),
            MinHeight = 220,
            Child = scoreContent
        };

        _statsText = new TextBlock
        {
            Foreground = LinuxTheme.TextMuted,
            FontSize = 12,
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(2, 12, 2, 8)
        };
        _metricsText = new TextBlock
        {
            Foreground = LinuxTheme.TextDim,
            FontFamily = LinuxTheme.MonoFont,
            FontSize = 11.5,
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(2, 4, 2, 0)
        };

        var rightStack = new StackPanel();
        rightStack.Children.Add(_scoreCard);
        rightStack.Children.Add(_statsText);
        rightStack.Children.Add(_metricsText);

        var rightColumn = new Border
        {
            Background = LinuxTheme.PanelDark,
            BorderBrush = LinuxTheme.BorderDark,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(10),
            Padding = new Thickness(14),
            Child = rightStack
        };
        Grid.SetColumn(rightColumn, 2);
        mainGrid.Children.Add(rightColumn);

        root.Children.Add(mainGrid);
        Content = root;

        _uiUpdateTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(35) };
        _uiUpdateTimer.Tick += (_, _) => ProcessEventQueue();
        _uiUpdateTimer.Start();

        _licenseCheckTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(30) };
        _licenseCheckTimer.Tick += (_, _) => _licenseText.Text = LicenseManager.GetStatusText();
        _licenseCheckTimer.Start();

        Closed += (_, _) =>
        {
            _isClosed = true;
            _uiUpdateTimer.Stop();
            _licenseCheckTimer.Stop();
            _httpClient.Dispose();

            foreach (var bmp in _imageCache.Values)
            {
                bmp.Dispose();
            }
            _imageCache.Clear();
            _imageCacheOrder.Clear();
        };
    }

    private void SetWindowIcon()
    {
        try
        {
            using Stream? iconStream = Assembly.GetExecutingAssembly().GetManifestResourceStream("CaseBattleHelper.Resources.app.ico");
            if (iconStream != null)
            {
                Icon = new WindowIcon(iconStream);
            }
        }
        catch
        {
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
                _statusText.Text = s.Length > 100 ? s.Substring(0, 100) : s;
            }
            else if (ev.Kind == "log" && ev.Payload is string m)
            {
                AppendLog(m, LinuxTheme.TextMuted);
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

        RenderTape();

        if (latestSignal != null)
        {
            UpdateScoreUi(latestSignal);
        }

        _slotsCountText.Text = $"slots {_visibleSlots}  ·  +{newDrops.Count}  ·  icons live";
    }

    private void RenderTape()
    {
        _tapeRow.Children.Clear();

        int count = 0;
        foreach (var item in _recentDrops)
        {
            if (count >= _visibleSlots) break;
            count++;

            var tier = LinuxTheme.GetTier(item.Price);

            var cardGrid = new Grid();
            cardGrid.RowDefinitions.Add(new RowDefinition(80, GridUnitType.Pixel));
            cardGrid.RowDefinitions.Add(new RowDefinition(42, GridUnitType.Pixel));
            cardGrid.RowDefinitions.Add(new RowDefinition(GridLength.Star));

            if (!string.IsNullOrEmpty(item.Image) && _imageCache.TryGetValue(item.Image, out var bmp))
            {
                var img = new Image
                {
                    Source = bmp,
                    Width = 68,
                    Height = 68,
                    Stretch = Stretch.Uniform,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center
                };
                Grid.SetRow(img, 0);
                cardGrid.Children.Add(img);
            }

            if (item.Multiplier >= 3.0)
            {
                var multText = new TextBlock
                {
                    Text = $"×{item.Multiplier:0.0}",
                    Foreground = LinuxTheme.AccentOrange,
                    FontSize = 10,
                    FontWeight = FontWeight.Bold,
                    HorizontalAlignment = HorizontalAlignment.Right,
                    VerticalAlignment = VerticalAlignment.Top
                };
                Grid.SetRow(multText, 0);
                cardGrid.Children.Add(multText);
            }

            string displayName = item.Name.Length <= 34 ? item.Name : item.Name.Substring(0, 32) + "…";
            var nameText = new TextBlock
            {
                Text = displayName,
                Foreground = LinuxTheme.TextWhite,
                FontSize = 11,
                TextWrapping = TextWrapping.Wrap,
                VerticalAlignment = VerticalAlignment.Top
            };
            Grid.SetRow(nameText, 1);
            cardGrid.Children.Add(nameText);

            var priceText = new TextBlock
            {
                Text = $"{item.Price:0}₽",
                Foreground = tier.Price,
                FontSize = 16,
                FontWeight = FontWeight.Bold,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Bottom
            };
            Grid.SetRow(priceText, 2);
            cardGrid.Children.Add(priceText);

            var accentBar = new Border
            {
                Width = 3,
                Height = 154,
                Background = tier.Price,
                VerticalAlignment = VerticalAlignment.Center,
                HorizontalAlignment = HorizontalAlignment.Left
            };

            var cardInner = new DockPanel();
            DockPanel.SetDock(accentBar, Dock.Left);
            cardInner.Children.Add(accentBar);

            var bodyBorder = new Border
            {
                Padding = new Thickness(8, 10, 10, 10),
                Child = cardGrid
            };
            cardInner.Children.Add(bodyBorder);

            var card = new Border
            {
                Width = 138,
                Height = 176,
                Background = tier.Fill,
                BorderBrush = tier.Outline,
                BorderThickness = new Thickness(1.5),
                CornerRadius = new CornerRadius(8),
                Child = cardInner
            };

            _tapeRow.Children.Add(card);
        }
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
                Bitmap? thumb = null;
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
                        thumb = Bitmap.DecodeToWidth(ms, 68);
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
                    Dispatcher.UIThread.Post(() => CacheAndRefreshImage(url, thumb));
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

    private void CacheAndRefreshImage(string url, Bitmap thumb)
    {
        if (_isClosed)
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

        RenderTape();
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

            if (_imageCache.Remove(oldest, out Bitmap? removed))
            {
                removed.Dispose();
            }
        }
    }

    private void UpdateScoreUi(SignalResult signal)
    {
        var theme = LinuxTheme.StateColors.GetValueOrDefault(signal.Level, LinuxTheme.StateColors["COLD"]);

        _scoreCard.Background = theme.Bg;
        _scoreNumberText.Foreground = theme.Fg;
        _scoreLevelText.Foreground = theme.Fg;
        _recommendationText.Foreground = theme.Fg;

        _scoreNumberText.Text = $"{signal.Score:0}";
        _scoreLevelText.Text = signal.Level;
        _recommendationText.Text = signal.Title;
        _statsText.Text = signal.Detail;

        _lastScore = signal.Score;
        _gaugeFill.Background = theme.Bar;
        UpdateGaugeWidth(signal.Score);

        var metrics = _analyzer.GetMetrics();
        _metricsText.Text =
            $"window n={metrics["n"]:0}   avg {metrics["avg_price"]:0}₽\n" +
            $"momentum ×{metrics["momentum"]:0.00}   ×3+ {metrics["high_mult_share"] * 100.0:0}%\n" +
            $"fat {metrics["fat_share"] * 100.0:0}%   кейсы {metrics["case_open_rate"] * 100.0:0}%\n" +
            $"темп ~{_analyzer.GetDropsPerMinute():0}/мин   total {_analyzer.TotalDropsAnalyzed}";
    }

    private void UpdateGaugeWidth(double score)
    {
        double trackWidth = _gaugeTrack.Bounds.Width;
        if (trackWidth <= 0) trackWidth = 260;
        _gaugeFill.Width = Math.Max(4, trackWidth * Math.Clamp(score, 0.0, 100.0) / 100.0);
    }

    private void AppendDropLog(DropItem drop, SignalResult signal)
    {
        var tier = LinuxTheme.GetTier(drop.Price);
        string mult = drop.Multiplier > 0.0 ? $" ×{drop.Multiplier:0.0}" : "";
        string caseTitle = string.IsNullOrEmpty(drop.CaseTitle) ? "" : $" [{drop.CaseTitle}]";
        string skinName = drop.Name.Length > 48 ? drop.Name.Substring(0, 48) : drop.Name;

        string line = $"{drop.Price,7:0}₽{mult}  [{signal.Score,3:0}]  {skinName}{caseTitle}";
        AppendLog(line, tier.Price);
    }

    private void AppendLog(string text, ISolidColorBrush color)
    {
        _logPanel.Children.Add(new TextBlock
        {
            Text = text,
            Foreground = color,
            FontFamily = LinuxTheme.MonoFont,
            FontSize = 12,
            TextWrapping = TextWrapping.NoWrap
        });

        while (_logPanel.Children.Count > MaxLogLines)
        {
            _logPanel.Children.RemoveAt(0);
        }

        _logScroll.ScrollToEnd();
    }
}
