namespace POE2Radar.Core.Game;

/// <summary>Ranks marginal rune propagation using client-confirmed slots or an explicitly estimated unknown-slot model.</summary>
public static class ExpeditionRunePriority
{
    public static Dictionary<string, double> DefaultWeights() => new(StringComparer.OrdinalIgnoreCase)
    {
        ["Opulent"] = 100, ["Power"] = 80, ["Death"] = 60, ["Bond"] = 60,
        ["Time"] = 40, ["Oath"] = 40, ["Rebirth"] = 35, ["Ward"] = -100
    };

    public sealed record Contribution(string Rune,double Weight,double Probability=1);
    public sealed record Choice(string Rune, double Weight, string Recipe, bool VerifiedSlot,
        double ConfiguredWeight=0,IReadOnlyList<Contribution>? PropagationRunes=null)
    {
        public string GuaranteedNames => string.Join(" + ",(PropagationRunes ?? Array.Empty<Contribution>()).Where(r=>r.Probability>=1).Select(r=>r.Rune));
    }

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
        int holes, int verifiedSlot = 0, ushort guaranteedMask=0,IReadOnlyDictionary<string,double>? previousChances=null)
    {
        if(verifiedSlot>0 && verifiedSlot<=holes)guaranteedMask=(ushort)(1<<(verifiedSlot-1));
        Choice best=new("",0,"",false);
        bool found=false;
        foreach(var offer in offers)
        {
            var names=offer.Runes.Split(" · ",StringSplitOptions.TrimEntries|StringSplitOptions.RemoveEmptyEntries);
            var runes=new Dictionary<string,Contribution>(StringComparer.OrdinalIgnoreCase);
            for(int i=0;i<names.Length;i++)
            {
                if(verifiedSlot>holes)continue;
                double weight=weights.TryGetValue(names[i],out var value)?value:1;
                if(!double.IsFinite(weight))continue;
                int copies=names.Count(name=>name.Equals(names[i],StringComparison.OrdinalIgnoreCase));
                double chance=guaranteedMask!=0 ? ((guaranteedMask&(1<<i))!=0?1:0)
                    : RunePropagation.UnknownSlotsChance(copies,names.Length,.25);
                if(runes.TryGetValue(names[i],out var old))chance=Math.Max(chance,old.Probability);
                runes[names[i]]=new(names[i],weight,chance);
            }
            double total=0,bestMarginal=double.NegativeInfinity;
            Contribution? primary=null;
            foreach(var rune in runes.Values)
            {
                double previous=previousChances?.GetValueOrDefault(rune.Rune)??0;
                double marginal=Math.Max(0,rune.Weight)*RunePropagation.Marginal(previous,rune.Probability);
                total+=marginal;
                if(marginal>bestMarginal || marginal==bestMarginal && rune.Probability>(primary?.Probability??0))
                { primary=rune;bestMarginal=marginal; }
            }
            if(!found || total>best.Weight)
            {
                found=true;
                best=new(primary?.Rune??"",total,string.IsNullOrWhiteSpace(offer.Name)?offer.Description:offer.Name,
                    guaranteedMask!=0 && primary?.Probability>=1,primary?.Weight??0,runes.Values.ToArray());
            }
        }
        return best;
    }
}
