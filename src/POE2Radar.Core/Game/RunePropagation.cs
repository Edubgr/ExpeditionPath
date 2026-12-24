namespace POE2Radar.Core.Game;

public static class RunePropagation
{
    // Fallback only when the client's propagation slots are unavailable. Assumes uniform slot selection,
    // one base slot, and at most one additional distinct slot with the configured event chance.
    public static double UnknownSlotsChance(int occurrences,int slots,double extraChance)
    {
        if(slots<1 || occurrences<1)return 0;
        if(occurrences>=slots)return 1;
        double none=(slots-occurrences)/(double)slots;
        return 1-none*((1-Math.Clamp(extraChance,0,1))+Math.Clamp(extraChance,0,1)*(slots-occurrences-1)/(slots-1));
    }
    public static double Marginal(double previous,double chance) => (1-Math.Clamp(previous,0,1))*Math.Clamp(chance,0,1);
    public static double After(double previous,double chance) => Math.Clamp(previous,0,1)+Marginal(previous,chance);
}
