namespace POE2Radar.Core.Game;

/// <summary>Compares only the mutually exclusive rewards read from the open panel.</summary>
public static class RuneshapeRecommendation
{
    public sealed record Choice(int RowIndex, double Exalted, int UnpricedCount,
        string Rune = "", double RuneWeight = 0, double Score = 0, int UnknownRuneCount = 0, string RecipeRunes = "", double PriorityBonus = 0,
        double RunePenalty = 0, string AvoidedRunes = "", bool GuaranteedRune=false, double ConfiguredRuneWeight=0,double SecondaryScore=0);

    public static Choice? Choose(IReadOnlyList<Poe2Runeforge.RuneReward> rows, Func<string, double?>? priceEx,
        IReadOnlyDictionary<string, double>? runeWeights = null,
        Func<Poe2Runeforge.RuneReward, IReadOnlyList<RuneMonolithCatalog.Offer>>? recipes = null,
        double scorePerEx = 1, IReadOnlySet<string>? blockedRunes = null,IReadOnlyDictionary<string,double>? previousChances=null)
    {
        int best = -1, missing = 0, unknownRunes = 0;
        double bestTotal = 0, bestScore = double.NegativeInfinity, bestRuneWeight = 0;
        string bestRune = "", bestRecipe = "";
        double bestPriority = 0;
        double bestPenalty = 0; string bestAvoided = "";
        bool bestGuaranteed=false;double bestConfigured=0;
        double bestSecondary=0;
        if (!double.IsFinite(scorePerEx) || scorePerEx < 0) throw new ArgumentOutOfRangeException(nameof(scorePerEx));
        for (int i = 0; i < rows.Count; i++)
        {
            var unit = priceEx?.Invoke(rows[i].Name);
            double total = unit.GetValueOrDefault() * rows[i].Count;
            bool priced = unit is > 0 && rows[i].Count > 0 && double.IsFinite(total);
            if (!priced) { missing++; total = 0; }
            ExpeditionRunePriority.Choice? rune = null;
            string pattern = "";
            double priority = ExpeditionSpecialReward.Bonus(rows[i].Name);
            double secondary=ExpeditionSpecialReward.SecondaryValue(rows[i].Name);
            double penalty = 0; string avoided = "";
            if (recipes is not null)
            {
                var matches = recipes(rows[i]);
                var preferences = matches.Select(o => ExpeditionRunePriority.Preference(o,
                    runeWeights ?? ExpeditionRunePriority.DefaultWeights(), blockedRunes)).ToArray();
                if (preferences.Any(p => p.Blocked)) continue;
                if (preferences.Length > 0)
                {
                    var worst = preferences.MaxBy(p => p.Penalty)!;
                    penalty = worst.Penalty; avoided = worst.AvoidedRunes;
                }
                if (matches.Count > 0) priority = Math.Max(priority, matches.Max(o => ExpeditionSpecialReward.Bonus(o.Name, o.Description)));
                if(matches.Count>0)secondary=Math.Max(secondary,matches.Max(o=>ExpeditionSpecialReward.SecondaryValue(o.Name,o.Description)));
                // A reward can belong to different recipes. Never pick the best rune from
                // an arbitrary alternative: score runes only when the sequence is unambiguous.
                var patterns = matches.Select(m => m.Runes).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
                if (patterns.Length == 1 && !string.IsNullOrWhiteSpace(patterns[0]))
                {
                    pattern = patterns[0];
                    rune = ExpeditionRunePriority.Choose(matches, runeWeights ?? ExpeditionRunePriority.DefaultWeights(),
                        matches.Max(m => m.Size),guaranteedMask:rows[i].GuaranteedMask,previousChances:previousChances);
                }
                else unknownRunes++;
            }
            if (!priced && string.IsNullOrEmpty(rune?.Rune) && priority <= 0 && secondary<=0 && penalty <= 0) continue;
            double score = total * scorePerEx + (rune?.Weight ?? 0) + priority + secondary - penalty;
            if (!double.IsFinite(score)) continue;
            if (best < 0 || score > bestScore || score == bestScore && total > bestTotal)
            {
                best = i; bestTotal = total; bestScore = score;
                bestRune = rune?.Rune ?? ""; bestRuneWeight = rune?.Weight ?? 0; bestRecipe = pattern;
                bestPriority = priority;
                bestPenalty = penalty; bestAvoided = avoided;
                bestGuaranteed=rune?.VerifiedSlot==true;bestConfigured=rune?.ConfiguredWeight??0;
                bestSecondary=secondary;
            }
        }
        return best < 0 ? null : new Choice(best, bestTotal, missing, bestRune, bestRuneWeight, bestScore, unknownRunes, bestRecipe, bestPriority, bestPenalty, bestAvoided,bestGuaranteed,bestConfigured,bestSecondary);
    }

    /// <summary>A configurable quality threshold, not a prediction of corruption outcomes.</summary>
    public static bool SuggestCorruption(Choice? best, double minimumScore, bool pricesRequired) =>
        best is not null && double.IsFinite(minimumScore) && minimumScore > 0 &&
        best.PriorityBonus <= 0 && best.UnknownRuneCount == 0 && (!pricesRequired || best.UnpricedCount == 0) &&
        best.Score < minimumScore;
}
