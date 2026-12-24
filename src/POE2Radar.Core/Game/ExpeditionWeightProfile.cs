namespace POE2Radar.Core.Game;

/// <summary>Editable collection of loot and remnant weights. The rune/price preset favors Grand Expedition.</summary>
public sealed class ExpeditionWeightProfile
{
    public Dictionary<string,double> RuneWeights { get; set; } = ExpeditionRunePriority.DefaultWeights();
    public HashSet<string> BlockedRunes { get; set; } = new(StringComparer.OrdinalIgnoreCase);
    public float RunicMap { get; set; } = 1;
    public float RunicLogbook { get; set; } = 1;
    public float NormalMonster { get; set; } = 0;
    public float CurrencyChest { get; set; } = 1;
    public float GoldCurrencyChestMultiplier { get; set; } = 3;
    public float CurrencyTailMultiplier { get; set; } = 3;
    public float ArtifactChest { get; set; } = 0;
    public float MapChest { get; set; } = .1f;
    public float UniqueChest { get; set; } = .1f;
    public float OtherChest { get; set; } = 0;
    public int CaveRunic { get; set; } = 0;
    public int CaveArtifact { get; set; } = 0;
    public int BossRunic { get; set; } = 0;
    public float MonolithBase { get; set; } = 10;
    public float SlotScore { get; set; } = 2;
    public float LateLargeScore { get; set; } = 5;
    public Dictionary<string, ExpeditionPlanner.RemnantWeight> Remnants { get; set; } = DefaultRemnants();

    public static Dictionary<string, ExpeditionPlanner.RemnantWeight> DefaultRemnants() =>
        ExpeditionPlanner.UpsideCatalog.ToDictionary(u => u.Key,
            u => new ExpeditionPlanner.RemnantWeight(u.DefaultMult, u.DefaultInc), StringComparer.OrdinalIgnoreCase);

    public static ExpeditionWeightProfile FubgunStyle() => new();

    public static ExpeditionWeightProfile OriginalLoot() => new()
    {
        RunicMap = 3, RunicLogbook = 3, NormalMonster = .2f,
        CurrencyChest = 2, ArtifactChest = 2, MapChest = 1.2f,
        UniqueChest = 1, OtherChest = .8f, CaveRunic = 3, CaveArtifact = 3, BossRunic = 10
    };

    private static float Safe(float v, float max = 100) => float.IsFinite(v) ? Math.Clamp(v, 0, max) : 0;

    public ExpeditionPlanner.RemnantWeight Remnant(string key)
    {
        if (Remnants is not null && Remnants.TryGetValue(key, out var weight) && weight is not null)
            return new(Safe(weight.Multiplier, 10), Safe(weight.Increase, 10));
        if ((key == "RarityMonster" || key == "RarityChest") && Remnants is not null && Remnants.TryGetValue("Rarity", out var legacy) && legacy is not null)
            return new(Safe(legacy.Multiplier, 10), Safe(legacy.Increase, 10));
        return DefaultRemnants().GetValueOrDefault(key, new ExpeditionPlanner.RemnantWeight());
    }

    public ExpeditionPlanner.Config ToConfig(HashSet<string> warnings, float seconds, float scorePerEx)
    {
        return new()
        {
            WarnKeys = new(warnings, StringComparer.OrdinalIgnoreCase),
            SearchThreads = 1, MaxSearchSeconds = Math.Clamp(seconds, 1, 20),
            HighValueFirstSeeds = 4, MonolithExWeight = Safe(scorePerEx, 2000),
            MonolithBaseScore = Safe(MonolithBase), RuneSlotScore = Safe(SlotScore), LateLargeSlotScore = Safe(LateLargeScore),
            RunicMonsterWeight = Safe(RunicMap), RunicMonsterLogbookWeight = Safe(RunicLogbook),
            NormalMonsterWeight = Safe(NormalMonster), ChestCurrencyWeight = Safe(CurrencyChest),
            GoldCurrencyChestMultiplier = Math.Max(1, Safe(GoldCurrencyChestMultiplier, 10)),
            CurrencyTailMultiplier = Math.Max(1, Safe(CurrencyTailMultiplier, 10)),
            ChestLeagueWeight = Safe(ArtifactChest), ChestMapsWeight = Safe(MapChest),
            ChestUniquesWeight = Safe(UniqueChest), ChestOtherWeight = Safe(OtherChest),
            LogbookCaveRunicMul = Math.Clamp(CaveRunic, 0, 30), LogbookCaveArtifactMul = Math.Clamp(CaveArtifact, 0, 30),
            LogbookBossRunicMul = Math.Clamp(BossRunic, 0, 30),
            RemnantWeights = ExpeditionPlanner.UpsideCatalog.ToDictionary(u => u.Key, u => Remnant(u.Key),
                StringComparer.OrdinalIgnoreCase)
        };
    }
}
