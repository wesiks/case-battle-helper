using System;
using System.Collections.Generic;
using System.Linq;
using CaseBattleHelper.Models;

namespace CaseBattleHelper.Core;

public sealed class DropAnalyzer
{
    private const double MinMultiplierThreshold = 3.0;
    private const double GodMultiplierThreshold = 7.0;

    private readonly int _windowSize = 80;
    private readonly int _shortWindowSize = 10;

    private readonly LinkedList<DropItem> _dropsHistory = new();
    private readonly Queue<double> _timestamps = new();

    public int ConsecutiveDryDrops { get; private set; }
    public int WinStreak { get; private set; }
    public int PreviousDroughtLength { get; private set; }
    public int TotalDropsAnalyzed { get; private set; }

    public SignalResult CurrentSignal { get; private set; }

    private double _smoothedScore = 42.0;

    public DropAnalyzer()
    {
        CurrentSignal = new SignalResult("COLD", 32.0, "Ждать", "Мало данных — копим ленту…");
    }

    public SignalResult ProcessDrop(DropItem drop)
    {
        AppendDrop(drop);
        CurrentSignal = CalculateSignal();
        return CurrentSignal;
    }

    public SignalResult ProcessDrops(IEnumerable<DropItem> drops)
    {
        bool added = false;
        foreach (var d in drops)
        {
            AppendDrop(d);
            added = true;
        }

        if (added)
        {
            CurrentSignal = CalculateSignal();
        }
        return CurrentSignal;
    }

    private void AppendDrop(DropItem drop)
    {
        _dropsHistory.AddLast(drop);
        while (_dropsHistory.Count > 800)
        {
            _dropsHistory.RemoveFirst();
        }

        _timestamps.Enqueue(drop.Timestamp);
        while (_timestamps.Count > 60)
        {
            _timestamps.Dequeue();
        }

        TotalDropsAnalyzed++;

        var window = GetLastDrops(Math.Min(_windowSize, _dropsHistory.Count));
        var (median, p80) = GetMedianAndPercentile(window, 0.8);

        if (IsDryDrop(drop, median) && !IsHotDrop(drop, p80))
        {
            ConsecutiveDryDrops++;
            if (ConsecutiveDryDrops == 1)
            {
                PreviousDroughtLength = 0;
            }
            WinStreak = 0;
            return;
        }

        bool hot = IsHotDrop(drop, p80);
        if (ConsecutiveDryDrops > 0)
        {
            PreviousDroughtLength = ConsecutiveDryDrops;
        }
        else if (!hot)
        {
            PreviousDroughtLength = 0;
        }

        WinStreak = hot ? (WinStreak + 1) : 0;
        ConsecutiveDryDrops = 0;
    }

    private List<DropItem> GetLastDrops(int count)
    {
        return _dropsHistory.TakeLast(count).ToList();
    }

    public IReadOnlyList<DropItem> GetHistory(int count)
    {
        return GetLastDrops(count);
    }

    public double GetDropsPerMinute()
    {
        var list = _timestamps.ToList();
        if (list.Count < 2) return 0.0;

        double deltaSeconds = list[^1] - list[0];
        if (deltaSeconds <= 0.0) return 0.0;

        return (list.Count - 1) / deltaSeconds * 60.0;
    }

    public Dictionary<string, double> GetMetrics()
    {
        var window = GetLastDrops(_windowSize);
        var shortWindow = GetLastDrops(_shortWindowSize);

        if (window.Count == 0)
        {
            return new Dictionary<string, double>
            {
                ["n"] = 0.0,
                ["avg_price"] = 0.0,
                ["momentum"] = 1.0,
                ["high_mult_share"] = 0.0,
                ["fat_share"] = 0.0,
                ["case_open_rate"] = 0.0,
                ["short_mult"] = 0.0,
                ["short_avg"] = 0.0,
                ["short_fat"] = 0.0,
                ["median"] = 0.0,
                ["p80"] = 0.0
            };
        }

        int count = window.Count;
        double avgPrice = window.Average(d => d.Price);
        double shortAvgPrice = shortWindow.Count > 0 ? shortWindow.Average(d => d.Price) : avgPrice;
        var (median, p80) = GetMedianAndPercentile(window, 0.8);

        double momentum = avgPrice > 1.0 ? (shortAvgPrice / avgPrice) : 1.0;
        double highMultShare = (double)window.Count(d => d.Multiplier >= MinMultiplierThreshold) / count;
        double fatShare = (double)window.Count(d => IsFatItem(d, p80)) / count;
        double caseOpenRate = (double)window.Count(d => d.CaseId == 1) / count;

        double shortMultShare = shortWindow.Count > 0 ? ((double)shortWindow.Count(d => d.Multiplier >= MinMultiplierThreshold) / shortWindow.Count) : 0.0;
        double shortFatShare = shortWindow.Count > 0 ? ((double)shortWindow.Count(d => IsFatItem(d, p80)) / shortWindow.Count) : 0.0;

        return new Dictionary<string, double>
        {
            ["n"] = count,
            ["avg_price"] = avgPrice,
            ["momentum"] = momentum,
            ["high_mult_share"] = highMultShare,
            ["fat_share"] = fatShare,
            ["case_open_rate"] = caseOpenRate,
            ["short_mult"] = shortMultShare,
            ["short_avg"] = shortAvgPrice,
            ["short_fat"] = shortFatShare,
            ["median"] = median,
            ["p80"] = p80
        };
    }

    public SignalResult CalculateSignal()
    {
        var metrics = GetMetrics();
        if (metrics["n"] < 10.0)
        {
            return new SignalResult("COLD", 32.0, "Ждать", "Мало данных — копим ленту…");
        }

        double score = 35.0;
        var reasons = new List<string>();
        if (_dropsHistory.Last == null)
        {
            return new SignalResult("COLD", 32.0, "Ждать", "Мало данных — копим ленту…");
        }
        DropItem lastDrop = _dropsHistory.Last.Value;

        double momentum = metrics["momentum"];
        double p80 = metrics["p80"];
        double median = metrics["median"];

        if (momentum >= 1.6)
        {
            score += 18.0;
            reasons.Add($"spike ×{momentum:0.00}");
        }
        else if (momentum >= 1.25)
        {
            score += 12.0;
            reasons.Add($"рост ×{momentum:0.00}");
        }
        else if (momentum >= 1.08)
        {
            score += 5.0;
        }
        else if (momentum <= 0.70)
        {
            score -= 18.0;
            reasons.Add($"просадка ×{momentum:0.00}");
        }
        else if (momentum <= 0.92)
        {
            score -= 10.0;
            reasons.Add($"слабее ×{momentum:0.00}");
        }

        double highMultShare = metrics["high_mult_share"];
        if (highMultShare >= 0.22)
        {
            score += 14.0;
            reasons.Add($"×3+ {highMultShare * 100.0:0}%");
        }
        else if (highMultShare >= 0.14)
        {
            score += 9.0;
            reasons.Add($"×3+ {highMultShare * 100.0:0}%");
        }
        else if (highMultShare >= 0.08)
        {
            score += 5.0;
        }
        else if (highMultShare < 0.05)
        {
            score -= 10.0;
            reasons.Add("мало ×3+");
        }

        double shortMult = metrics["short_mult"];
        if (shortMult >= 0.40)
        {
            score += 18.0;
            reasons.Add($"сейчас ×3+ {shortMult * 100.0:0}%");
        }
        else if (shortMult >= 0.25)
        {
            score += 12.0;
            reasons.Add($"сейчас ×3+ {shortMult * 100.0:0}%");
        }
        else if (shortMult >= 0.15)
        {
            score += 7.0;
        }
        else if (shortMult < 0.05)
        {
            score -= 8.0;
        }

        double shortFat = metrics["short_fat"];
        if (shortFat >= 0.40)
        {
            score += 14.0;
            reasons.Add($"сейчас жирные {shortFat * 100.0:0}%");
        }
        else if (shortFat >= 0.25)
        {
            score += 9.0;
            reasons.Add($"сейчас жирные {shortFat * 100.0:0}%");
        }
        else if (shortFat < 0.08)
        {
            score -= 6.0;
        }

        double fatShare = metrics["fat_share"];
        if (fatShare >= 0.25)
        {
            score += 8.0;
            reasons.Add($"жирные {fatShare * 100.0:0}%");
        }
        else if (fatShare >= 0.15)
        {
            score += 4.0;
        }
        else if (fatShare < 0.06)
        {
            score -= 5.0;
        }

        if (PreviousDroughtLength >= 8 && WinStreak >= 2)
        {
            score += Math.Min(16, 6 + PreviousDroughtLength / 3);
            reasons.Add($"после суши {PreviousDroughtLength}");
        }
        else if (ConsecutiveDryDrops >= 8)
        {
            score -= 14.0;
            reasons.Add($"сушь ×{ConsecutiveDryDrops}");
        }
        else if (ConsecutiveDryDrops >= 4)
        {
            score -= 8.0;
            reasons.Add($"тише ×{ConsecutiveDryDrops}");
        }

        if (WinStreak >= 4)
        {
            score += 14.0;
            reasons.Add($"heat×{WinStreak}");
        }
        else if (WinStreak >= 3)
        {
            score += 9.0;
            reasons.Add($"heat×{WinStreak}");
        }
        else if (WinStreak >= 2)
        {
            score += 5.0;
        }

        string itemName = GetTruncatedName(lastDrop);
        if (IsGodDrop(lastDrop))
        {
            score += 18.0;
            reasons.Add(itemName + " GOD");
        }
        else if (lastDrop.Multiplier >= 5.0)
        {
            score += 12.0;
            reasons.Add($"{itemName} ×{lastDrop.Multiplier:0.0}");
        }
        else if (lastDrop.Multiplier >= MinMultiplierThreshold)
        {
            score += 8.0;
            reasons.Add($"{itemName} ×{lastDrop.Multiplier:0.0}");
        }
        else if (IsFatItem(lastDrop, p80))
        {
            score += 7.0;
            reasons.Add($"{itemName} {lastDrop.Price:0}₽");
        }
        else if (IsDryDrop(lastDrop, median))
        {
            score -= 7.0;
        }
        else if (lastDrop.Multiplier < 1.2 && lastDrop.Price < median)
        {
            score -= 3.0;
        }

        double shortAvg = metrics["short_avg"];
        if (shortAvg > median * 1.35)
        {
            score += 8.0;
            reasons.Add("короткий avg↑");
        }
        else if (shortAvg < median * 0.70)
        {
            score -= 8.0;
            reasons.Add("короткий avg↓");
        }

        double clampedRaw = Math.Clamp(score, 0.0, 100.0);
        double alpha = clampedRaw >= _smoothedScore ? 0.48 : 0.55;
        _smoothedScore = (1.0 - alpha) * _smoothedScore + alpha * clampedRaw;
        double finalScore = Math.Clamp(_smoothedScore, 0.0, 100.0);

        string level;
        string title;
        string detail;

        if (finalScore >= 75.0)
        {
            level = "FIRE";
            title = "Открывать сейчас";
            detail = "Пик по короткой ленте — множители/жирные вспыхнули.";
        }
        else if (finalScore >= 55.0)
        {
            level = "HOT";
            title = "Можно открывать";
            detail = "Лента разогрелась — хороший момент.";
        }
        else if (finalScore >= 35.0)
        {
            level = "WARM";
            title = "Разогрев";
            detail = "Фон / лёгкий разогрев — можно ждать.";
        }
        else
        {
            level = "COLD";
            title = "Ждать";
            detail = "Слабая фаза по короткой ленте.";
        }

        if (reasons.Count > 0)
        {
            detail += " · " + string.Join("; ", reasons.Take(6));
        }

        return new SignalResult(level, finalScore, title, detail);
    }

    private static bool IsFatItem(DropItem item, double p80)
    {
        if (item.Multiplier >= 4.0) return true;
        return item.Price >= Math.Max(4000.0, p80);
    }

    private static bool IsGodDrop(DropItem item)
    {
        if (item.Multiplier >= GodMultiplierThreshold) return true;
        return item.Price >= 12000.0;
    }

    private static bool IsHotDrop(DropItem item, double p80)
    {
        return IsFatItem(item, p80) || (item.Multiplier >= MinMultiplierThreshold);
    }

    private static bool IsDryDrop(DropItem item, double median)
    {
        if (item.Multiplier < 1.15)
        {
            return item.Price < Math.Max(150.0, median * 0.45);
        }
        return false;
    }

    private static (double Median, double Percentile) GetMedianAndPercentile(IReadOnlyList<DropItem> list, double percentile)
    {
        if (list.Count == 0) return (0.0, 0.0);
        var prices = new double[list.Count];
        for (int i = 0; i < list.Count; i++)
        {
            prices[i] = list[i].Price;
        }
        Array.Sort(prices);

        int mid = prices.Length / 2;
        double median = prices.Length % 2 != 0 ? prices[mid] : (prices[mid - 1] + prices[mid]) / 2.0;
        int idx = (int)Math.Clamp(Math.Round((prices.Length - 1) * percentile), 0, prices.Length - 1);
        return (median, prices[idx]);
    }

    private static string GetTruncatedName(DropItem drop)
    {
        if (!string.IsNullOrEmpty(drop.CaseTitle))
        {
            return drop.CaseTitle.Length <= 22 ? drop.CaseTitle : drop.CaseTitle.Substring(0, 20) + "…";
        }
        if (!string.IsNullOrEmpty(drop.Name))
        {
            return drop.Name.Length <= 22 ? drop.Name : drop.Name.Substring(0, 20) + "…";
        }
        return "дроп";
    }
}
