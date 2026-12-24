namespace POE2Radar.Core.Game;

/// <summary>Offline ranking of possible recipe runes; not a read of the propagation slot.</summary>
public static class ExpeditionRunePriority
{
    public static Dictionary<string, double> DefaultWeights() => new(StringComparer.OrdinalIgnoreCase)
    {
        ["Opulent"] = 100, ["Power"] = 80, ["Death"] = 60, ["Bond"] = 60,
        ["Time"] = 40, ["Oath"] = 40, ["Rebirth"] = 35, ["Ward"] = -100
    };

    public sealed record Choice(string Rune, double Weight, string Recipe, bool VerifiedSlot);

    public sealed record RecipePreference(double Penalty, bool Blocked, string AvoidedRunes);
    public static RecipePreference Preference(RuneMonolithCatalog.Offer offer, IReadOnlyDictionary<string,double> weights,
        IReadOnlySet<string>? blocked = null)
    {
        double penalty = 0; bool forbidden = false;
        var avoided = new List<string>();
        foreach (var rune in offer.Runes.Split(" · ", StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
            .Distinct(StringComparer.OrdinalIgnoreCase))
        {
            bool isBlocked = blocked?.Contains(rune) == true;
            double weight = weights.TryGetValue(rune, out var value) && double.IsFinite(value) ? value : 1;
            if (weight < 0) penalty += -weight;
            if (isBlocked || weight < 0) avoided.Add(rune);
            forbidden |= isBlocked;
        }
        return new(penalty,forbidden,string.Join(", ",avoided));
    }

    public static Choice Choose(IEnumerable<RuneMonolithCatalog.Offer> offers, IReadOnlyDictionary<string, double> weights,
        int holes, int verifiedSlot = 0)
    {
        Choice best = new("", 0, "", false);
        foreach (var offer in offers)
        {
            var runes = offer.Runes.Split(" · ", StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
            // A given recipe may not fill every slot. Only rank actual available recipe runes.
            for (int i = 0; i < runes.Length; i++)
            {
                if (verifiedSlot > 0 && i != verifiedSlot - 1) continue;
                if (verifiedSlot > holes) continue;
                var weight = weights.TryGetValue(runes[i], out var value) ? value : 1;
                if (!double.IsFinite(weight) || weight <= 0) continue;
                // The gold propagation slot is not decoded by the reader. Discount unverified candidates.
                weight *= verifiedSlot > 0 ? 1 : 0.5;
                if (weight > best.Weight)
                    best = new(runes[i], weight, string.IsNullOrWhiteSpace(offer.Name) ? offer.Description : offer.Name,
                        verifiedSlot > 0);
            }
        }
        return best;
    }
}
