using System.Text.RegularExpressions;

namespace POE2Radar.Core.Game;

public static class ExpeditionSpecialReward
{
    public const double VeryRareUniqueBonus = 5000;
    public const double RareUniqueBonus = 0;

    public static double SecondaryValue(string name,string description="")
    {
        string text=Regex.Replace(DisplayName(name+" "+description),@"\s+"," ");
        if(Regex.IsMatch(text,@"\bVery Rare Unique\b",RegexOptions.IgnoreCase))return 0;
        return Regex.IsMatch(text,@"\bRare Unique(?:\s+Items?)?\b|\bUnique Belt\b|\b5\s*x?\s*Random Currency\b",RegexOptions.IgnoreCase)?1:0;
    }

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
