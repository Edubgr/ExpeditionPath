using System.Text.RegularExpressions;

namespace POE2Radar.Core.Game;

public static class ExpeditionSpecialReward
{
    public const double VeryRareUniqueBonus = 5000;
    public const double RareUniqueBonus = 1000;

    public static string DisplayName(string text) => Regex.Replace(text ?? "", @"\[(?:[^\]|]+\|)?([^\]]+)\]", "$1").Trim();

    /// <summary>A strategic score bonus, never a market quote for an unidentified unique.</summary>
    public static double Bonus(string name, string description = "")
    {
        string text = Regex.Replace(DisplayName(name + " " + description), @"\s+", " ");
        if (Regex.IsMatch(text, @"\bVery Rare Unique(?:\s+Items?)?\b", RegexOptions.IgnoreCase)) return VeryRareUniqueBonus;
        if (Regex.IsMatch(text, @"\bRare Unique(?:\s+Items?)?\b", RegexOptions.IgnoreCase)) return RareUniqueBonus;
        return 0;
    }
}
