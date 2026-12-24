namespace POE2Radar.Core.Game;

/// <summary>Ranks alternative reward recipes, without adding mutually exclusive rewards.</summary>
public static class ExpeditionRewardValue
{
    public sealed record Choice(string Reward, int Count, double Exalted, ExpeditionRunePriority.Choice Rune, bool Priced,
        double PriorityBonus = 0, double RunePenalty = 0, bool Blocked = false, string AvoidedRunes = "",double SecondaryScore=0);

    public static Choice Choose(IReadOnlyList<RuneMonolithCatalog.Offer> offers,
        IReadOnlyDictionary<string, double> weights, int holes, int verifiedSlot,
        Func<string, double?>? priceEx, double? scorePerEx = null, IReadOnlySet<string>? blockedRunes = null, ushort guaranteedMask=0)
    {
        Choice? best = null;
        Choice? blockedFallback = null;
        double bestScore = double.NegativeInfinity;
        foreach (var offer in offers)
        {
            var rune = ExpeditionRunePriority.Choose(new[] { offer }, weights, holes, verifiedSlot,guaranteedMask);
            var preference = ExpeditionRunePriority.Preference(offer, weights, blockedRunes);
            var unit = offer.Name.Length == 0 ? null : priceEx?.Invoke(offer.Name);
            var count = Math.Max(1, offer.Count);
            var total = unit.GetValueOrDefault() * count;
            bool priced = unit is > 0 && double.IsFinite(total);
            var candidate = new Choice(offer.DisplayName,
                count, priced ? total : 0, rune, priced, ExpeditionSpecialReward.Bonus(offer.Name, offer.Description),
                preference.Penalty, preference.Blocked, preference.AvoidedRunes,ExpeditionSpecialReward.SecondaryValue(offer.Name,offer.Description));
            if (preference.Blocked) { blockedFallback ??= candidate; continue; }
            // Choose the most valuable alternative, using rune priority as the tie breaker.
            // If no known value, preserve the original rune-focused choice.
            double score = scorePerEx is double factor && double.IsFinite(factor) && factor >= 0
                ? candidate.Exalted * factor + candidate.Rune.Weight : candidate.Exalted;
            score += candidate.PriorityBonus + candidate.SecondaryScore - candidate.RunePenalty;
            if (best is null || score > bestScore ||
                (score == bestScore && candidate.Rune.Weight > best.Rune.Weight))
            {
                best = candidate;
                bestScore = score;
            }
        }
        return best ?? blockedFallback ?? new Choice("", 0, 0, new ExpeditionRunePriority.Choice("", 0, "", false), false);
    }
}
