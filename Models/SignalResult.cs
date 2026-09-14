namespace CaseBattleHelper.Models;

public sealed class SignalResult
{
    public string Level { get; set; } = "COLD";
    public double Score { get; set; } = 35.0;
    public string Title { get; set; } = "Ждать";
    public string Detail { get; set; } = "";

    public SignalResult(string level, double score, string title, string detail)
    {
        Level = level;
        Score = score;
        Title = title;
        Detail = detail;
    }
}
