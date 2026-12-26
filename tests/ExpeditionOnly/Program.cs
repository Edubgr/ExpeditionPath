using POE2Radar.Core.Game;
using Vec = System.Numerics.Vector2;

void Check(bool value, string description)
{
    if (!value) throw new Exception("FAIL: " + description);
    Console.WriteLine("OK: " + description);
}

var weights = ExpeditionRunePriority.DefaultWeights();
var offers = new RuneMonolithCatalog.Offer[] {
    new("Reward A", 1, 3, "Fire · Power · Cold", ""),
    new("Reward B", 1, 3, "Fire · Death · Opulent", "")
};
var estimated = ExpeditionRunePriority.Choose(offers, weights, 3);
Check(estimated.Rune == "Opulent" && Math.Abs(estimated.Weight-161*RunePropagation.UnknownSlotsChance(1,3,.25))<.000001 && !estimated.VerifiedSlot, "Unconfirmed propagation uses a per-remnant extra-slot estimate, never 25 percent per rune");
var verified = ExpeditionRunePriority.Choose(offers, weights, 3, 2);
Check(verified.Rune == "Power" && verified.Weight == 80 && verified.VerifiedSlot, "Verified gold slot constrains rune and receives the confirmed propagation priority");
Check(Poe2Expedition.IsPreparingGrandExpedition(true, true, false, 15, 15, 0), "Buried monolith is eligible");
Check(!Poe2Expedition.IsPreparingGrandExpedition(true, true, true, 15, 0, 15), "Detonated encounter is excluded");
Check(!Poe2Expedition.IsPreparingGrandExpedition(true, true, false, 15, -1, 0), "Unknown counter is excluded");

var a = new Vec(100, 100); var b = new Vec(150, 100);
var opulent = new Poe2Expedition.Target(1, a, default, Poe2Expedition.TargetKind.Monolith,
    "Expedition2Encounter", RuneName: "Opulent", RuneWeight: 100, RuneSlots: 4);
var power = new Poe2Expedition.Target(2, b, default, Poe2Expedition.TargetKind.Monolith,
    "Expedition2Encounter", RuneName: "Power", RuneWeight: 80, RuneSlots: 4);
var cfg = new ExpeditionPlanner.Config { MonolithExWeight = 0, MonolithBaseScore = 10, RuneSlotScore = 2, LateLargeSlotScore = 5 };
var snapshot = Poe2Expedition.Snapshot.None with
{
    HasEncounter = true, IsLogbook = true, CounterVerified = true, DetonatorGrid = new Vec(70, 100),
    TotalExplosives = 2, RemainingExplosives = 2, Targets = new[] { opulent, power }
};
double Score(Poe2Expedition.Snapshot s, params Vec[] path) =>
    ExpeditionPlanner.Evaluate(s, null, cfg, path, radiusOverride: 12, rangeOverride: 90).TotalScore;
Check(Score(snapshot, a, b) > Score(snapshot, b, a), "Higher value rune gets earlier explosive");
var duplicate = snapshot with { Targets = new[] { opulent, power with { RuneName = "Opulent", RuneWeight = 100 } } };
Check(Score(snapshot, a, b) > Score(duplicate, a, b), "Duplicate rune has no repeated priority bonus");
var bigFirst = snapshot with { Targets = new[] { opulent with { RuneSlots = 9 }, power with { RuneWeight = 100 } } };
Check(Score(bigFirst, b, a) > Score(bigFirst, a, b), "Large equal-weight monolith is better later");
Check(ExpeditionRunePriority.Choose(Array.Empty<RuneMonolithCatalog.Offer>(), weights, 5).Weight == 0, "No invented rune");

var marketOffers = new RuneMonolithCatalog.Offer[] {
    new("Cheap", 1, 3, "Fire · Power · Opulent", ""),
    new("Divine Orb", 2, 3, "Fire · Death · Cold", ""),
    new("Single expensive", 1, 3, "Fire · Power · Cold", "")
};
double? MarketPrice(string name) => name switch { "Cheap" => 10, "Divine Orb" => 100, "Single expensive" => 150, _ => null };
var marketChoice = ExpeditionRewardValue.Choose(marketOffers, weights, 3, 0, MarketPrice);
Check(marketChoice.Reward == "Divine Orb" && marketChoice.Count == 2 && marketChoice.Exalted == 200,
    "Stack of two divines ranks above a reward worth 150 ex, without summing alternative recipes");
Check(marketChoice.Rune.Rune == "Death", "Rune belongs to the selected priced recipe");
Check(ExpeditionRewardValue.Choose(marketOffers, weights, 3, 0, null).Rune.Rune == "Opulent",
    "Offline mode keeps the previous rune ranking");

var cheap = opulent with { ValueEx = 10 };
var costly = power with { ValueEx = 200, RuneName = "Fire", RuneWeight = 1 };
var priceCfg = new ExpeditionPlanner.Config
{
    MonolithExWeight = 2.5f, MonolithBaseScore = 10, RuneSlotScore = 2, LateLargeSlotScore = 5,
    HighValueFirstSeeds = 4, SearchThreads = 1, MaxSearchSeconds = 1
};
var oneCharge = snapshot with { TotalExplosives = 1, RemainingExplosives = 1, Targets = new[] { cheap, costly } };
var cheapRoute = ExpeditionPlanner.Evaluate(oneCharge, null, priceCfg, new[] { a }, radiusOverride: 12, rangeOverride: 90);
var richRoute = ExpeditionPlanner.Evaluate(oneCharge, null, priceCfg, new[] { b }, radiusOverride: 12, rangeOverride: 90);
Check(richRoute.TotalScore > cheapRoute.TotalScore && richRoute.TotalMonolithEx == 200,
    "Two-divine target outweighs a cheap monolith with the highest rune");
var result = await ExpeditionPlanner.SolveAsync(oneCharge, null, priceCfg, radiusOverride: 12, rangeOverride: 90);
Check(result.TotalMonolithEx == 200 && result.TotalWarningsHit == 0,
    "Search prefers reachable two-divine target even when farther from detonator");
Console.WriteLine("Testes de preços passaram.");

var farm = ExpeditionWeightProfile.FubgunStyle();
var farmConfig = farm.ToConfig(new HashSet<string>(), 10, 2.5f);
Check(farmConfig.RunicMonsterLogbookWeight == 1 && farmConfig.ChestCurrencyWeight == 1 &&
    farmConfig.MonolithExWeight == 2.5f && farmConfig.SearchThreads == 1,
    "Rune-farm preset keeps monetary priority and positive currency chest weight");
var original = ExpeditionWeightProfile.OriginalLoot().ToConfig(new HashSet<string>(), 5, 0);
Check(original.ChestCurrencyWeight == 2 && original.RunicMonsterLogbookWeight == 3 && original.ChestOtherWeight == .8f,
    "Original loot preset restores radar target scores");
var chestNear = new Poe2Expedition.Target(3, new Vec(b.X + 5, b.Y), default,
    Poe2Expedition.TargetKind.ChestCurrency, "ChestCurrency");
var chestAndReward = oneCharge with { Targets = new[] { costly, chestNear } };
var rewardOnly = oneCharge with { Targets = new[] { costly } };
double WithFarm(Poe2Expedition.Snapshot s) =>
    ExpeditionPlanner.Evaluate(s, null, farmConfig, new[] { b }, radiusOverride: 12, rangeOverride: 90).TotalScore;
Check(WithFarm(chestAndReward) > WithFarm(rewardOnly),
    "Nearby currency chest adds points without sacrificing two-divine monolith");
var onlyChest = oneCharge with { Targets = new[] { chestNear } };
Check(WithFarm(onlyChest) > 0, "Currency chest scores even with no monolith");
farm.CurrencyChest = 7.5f;
farm.Remnants["Quantity"] = new ExpeditionPlanner.RemnantWeight(2, .5f);
var adjusted = farm.ToConfig(new HashSet<string>(), 5, 0);
Check(adjusted.ChestCurrencyWeight == 7.5f && adjusted.RemnantWeights["Quantity"].Multiplier == 2 &&
    adjusted.RemnantWeights["Quantity"].Increase == .5f, "Custom target and remnant weights reach the planner");
Console.WriteLine("Testes dos pesos de loot passaram.");
var panelRewards = new Poe2Runeforge.RuneReward[] {
    new(1, "Single expensive", 10, 20, 300, 40),
    new(2, "Divine Orb", 10, 60, 300, 40)
};
var panelChoice = RuneshapeRecommendation.Choose(panelRewards, MarketPrice);
Check(panelChoice is { RowIndex: 1, Exalted: 200, UnpricedCount: 0 },
    "Panel recommendation compares full reward stacks and preserves the visible row");
var incompleteRows = panelRewards.Append(new Poe2Runeforge.RuneReward(1, "Unknown", 10, 100, 300, 40)).ToArray();
Check(RuneshapeRecommendation.Choose(incompleteRows, MarketPrice) is { RowIndex: 1, UnpricedCount: 1 },
    "Unknown panel rewards flag an incomplete comparison");
Check(RuneshapeRecommendation.Choose(panelRewards, _ => null) is null,
    "No panel recommendation without known prices");
Check(RuneshapeRecommendation.Choose(panelRewards, _ => double.NaN) is null,
    "Invalid prices cannot produce a panel recommendation");
Check(RuneshapeRecommendation.Choose(Array.Empty<Poe2Runeforge.RuneReward>(), MarketPrice) is null,
    "Closed or empty panel has no recommendation");
var balancedRows = new Poe2Runeforge.RuneReward[] {
    new(1, "Rune reward", 0, 0, 100, 20), new(1, "Cash reward", 0, 20, 100, 20)
};
IReadOnlyList<RuneMonolithCatalog.Offer> PanelRecipes(Poe2Runeforge.RuneReward row) =>
    [new(row.Name, 1, 2, row.Name == "Rune reward" ? "Fire · Opulent" : "Fire · Cold", "")];
double? BalancedPrice(string name) => name == "Rune reward" ? 10 : 30;
var runeBalanced = RuneshapeRecommendation.Choose(balancedRows, BalancedPrice, weights, PanelRecipes, 0.5);
Check(runeBalanced is { RowIndex: 0, Rune: "Opulent" } && Math.Abs(runeBalanced.RuneWeight-101*.625)<.000001 && Math.Abs(runeBalanced.Score-runeBalanced.RuneWeight-5)<.000001,
    "Strong candidate rune can outweigh a slightly more valuable reward");
Check(RuneshapeRecommendation.Choose(balancedRows, BalancedPrice, weights, PanelRecipes, 5)?.RowIndex == 1,
    "Increasing Score per divine can favor reward value over rune priority");
var changedWeights = new Dictionary<string, double>(weights) { ["Opulent"] = 0 };
Check(RuneshapeRecommendation.Choose(balancedRows, BalancedPrice, changedWeights, PanelRecipes, 0.5)?.RowIndex == 1,
    "Edited rune weights change the panel recommendation");
Check(RuneshapeRecommendation.Choose(balancedRows, null, weights, PanelRecipes, 0) is { RowIndex: 0, Exalted: 0, Rune: "Opulent" },
    "Rune recommendation works without market quotes");
IReadOnlyList<RuneMonolithCatalog.Offer> AmbiguousRecipes(Poe2Runeforge.RuneReward row) =>
    [new(row.Name, 1, 2, "Fire · Opulent", ""), new(row.Name, 1, 2, "Fire · Cold", "")];
Check(RuneshapeRecommendation.Choose(balancedRows, BalancedPrice, weights, AmbiguousRecipes, 0.5) is { RowIndex: 1, RuneWeight: 0, UnknownRuneCount: 2 },
    "Ambiguous recipe identities never invent a favorable rune");
var visibleRecipe = RuneMonolithCatalog.Instance.RecipesForReward("Exalted Orb", 3);
Check(visibleRecipe.Count == 1 && visibleRecipe[0].Runes == "Adaptive · Moon · Soul · Cyclonic",
    "Visible reward name and quantity identify its exact catalog recipe");
Check(RuneshapeRecommendation.SuggestCorruption(new(0, 1, 0, "Fire", .5, 1.5), 15, true),
    "Poor fully evaluated combinations can suggest corruption");
Check(!RuneshapeRecommendation.SuggestCorruption(new(0, 1, 1, "Fire", .5, 1.5), 15, true),
    "Missing reward prices prevent a corruption suggestion");
Check(!RuneshapeRecommendation.SuggestCorruption(new(0, 1, 0, "", 0, 1, 1), 15, false),
    "Unknown runes prevent a corruption suggestion");
Check(!RuneshapeRecommendation.SuggestCorruption(runeBalanced, 15, true) &&
    !RuneshapeRecommendation.SuggestCorruption(new(0, 1, 0, "Fire", .5, 1.5), 0, false),
    "Valuable runes are retained and zero disables corruption advice");
var balancedOffers = balancedRows.Select(row => PanelRecipes(row)[0]).ToArray();
Check(ExpeditionRewardValue.Choose(balancedOffers, weights, 2, 0, BalancedPrice, .5).Reward == "Rune reward",
    "Route and open-panel recipe choices use the same rune-plus-price balance");
Check(farmConfig.LateLargeSlotScore > 0,
    "Default farming profile keeps large-remnant late bonus enabled");
var rangeTargets = new[] {
    opulent with { Id = 21, Grid = new Vec(200, 100), RuneWeight = 0, ValueEx = 0 },
    opulent with { Id = 22, Grid = new Vec(300, 100), RuneWeight = 0, ValueEx = 0 }
};
var rangeSnapshot = snapshot with { DetonatorGrid = new Vec(100, 100), Targets = rangeTargets };
var rangeConfig = new ExpeditionPlanner.Config {
    MonolithBaseScore = 10, SearchThreads = 1, HighValueFirstSeeds = 2, MaxSearchSeconds = .3f
};
var rangePlan = await ExpeditionPlanner.SolveAsync(rangeSnapshot, null, rangeConfig, radiusOverride: 30, rangeOverride: 87);
Check(rangeTargets.All(t => rangePlan.Steps.Any(p => Vec.DistanceSquared(p.Grid, t.Grid) <= 30 * 30)),
    "Two remnants at distances 100 and 200 are reached with two charges using full 87-unit range");
var previousPoint = rangeSnapshot.DetonatorGrid;
foreach (var step in rangePlan.Steps) {
    Check(Vec.DistanceSquared(previousPoint, step.Grid) <= 87 * 87, "Rounded placement stays inside maximum range");
    previousPoint = step.Grid;
}
float[] identityCamera = [1,0,0,0, 0,1,0,0, 0,0,1,0, 0,0,0,1];
Check(WorldProjection.TryProject(default, identityCamera, 1920, 1080, out var centerScreen) &&
    centerScreen == new Vec(960, 540), "World overlay projects the center using camera coordinates");
var behindCamera = (float[])identityCamera.Clone(); behindCamera[15] = -1;
Check(!WorldProjection.TryProject(default, behindCamera, 1920, 1080, out _),
    "World overlay rejects points behind the camera");
var measuredBombs = new POE2Radar.Core.Game.Vector3[] {
    new() { X = 773.5f * Poe2.WorldToGridRatio, Y = 410.5f * Poe2.WorldToGridRatio },
    new() { X = 777.5f * Poe2.WorldToGridRatio, Y = 302.5f * Poe2.WorldToGridRatio }
};
float observedRange = ExpeditionGeometry.ObserveRange(measuredBombs, 0);
Check(observedRange > 108 && observedRange < 108.0741f,
    "Observed legal charge segment raises the range without exceeding its measured length");
Check(ExpeditionGeometry.ObserveRange(Array.Empty<POE2Radar.Core.Game.Vector3>(), observedRange) == observedRange,
    "Removing charges preserves this area's observed legal range");
Check(ExpeditionGeometry.ObserveRange(measuredBombs.Append(default).ToArray(), 87) == 87,
    "More than two unordered charges cannot inflate the inferred range");
var longerTargets = new[] { rangeTargets[0], rangeTargets[1] with { Grid = new Vec(340, 100) } };
var measuredPlan = await ExpeditionPlanner.SolveAsync(rangeSnapshot with { Targets = longerTargets }, null, rangeConfig,
    radiusOverride: 30, rangeOverride: observedRange);
Check(longerTargets.All(t => measuredPlan.Steps.Any(p => Vec.DistanceSquared(p.Grid, t.Grid) <= 900)),
    "Measured range and edge placement reach both targets in two charges");
Check(Score(bigFirst, a, new Vec(120, 145), b) < Score(bigFirst, a, b),
    "Empty charges cannot inflate the late-large-remnant bonus");
var overlapTargets = new[] {
    rangeTargets[0] with { Grid = new Vec(180, 80) },
    rangeTargets[1] with { Grid = new Vec(180, 120) }
};
var overlapSnapshot = rangeSnapshot with { TotalExplosives = 6, RemainingExplosives = 6, Targets = overlapTargets };
var overlapPlan = await ExpeditionPlanner.SolveAsync(overlapSnapshot, null, rangeConfig, radiusOverride: 30, rangeOverride: 87);
Check(overlapPlan.Steps.Count == 1 && overlapTargets.All(t => overlapPlan.Steps.Any(p => Vec.DistanceSquared(p.Grid, t.Grid) <= 900)),
    "Overlapping blast coverage captures two remnants with one charge and removes spare filler charges");
Check(Math.Abs(overlapPlan.Steps.Sum(p => p.ScoreDiff) - overlapPlan.TotalScore) < .000001,
    "Detailed score includes charge cost consistently");
var orderedBombs = new POE2Radar.Core.Game.Vector3[] {
    new() { X = 100 * Poe2.WorldToGridRatio, Y = 100 * Poe2.WorldToGridRatio },
    new() { X = 208 * Poe2.WorldToGridRatio, Y = 100 * Poe2.WorldToGridRatio },
    new() { X = 316 * Poe2.WorldToGridRatio, Y = 100 * Poe2.WorldToGridRatio }
};
float orderedRange = ExpeditionGeometry.ObserveOrderedRange(orderedBombs, new uint[] { 10, 20, 30 }, 0);
Check(orderedRange > 107.9f && orderedRange < 108,
    "Three placed charges retain the observed consecutive range without using the first-to-last distance");
Check(ExpeditionGeometry.ObserveOrderedRange(new[] { orderedBombs[2], orderedBombs[0], orderedBombs[1] },
    new uint[] { 30, 10, 20 }, 0) == orderedRange,
    "Entity enumeration order does not alter consecutive charge measurements");
Check(ExpeditionClientRange.Calculate(108, 0) == 108 && ExpeditionClientRange.Calculate(90, 0) == 90,
    "Client placement ranges distinguish logbook and regular expedition");
Check(ExpeditionClientRange.Calculate(108, 25) == 135 && ExpeditionClientRange.Calculate(90, 25) == 112,
    "Client range modifiers use the game's integer rounding");
Check(ExpeditionClientRange.Calculate(108, -25) == 81 && ExpeditionClientRange.Calculate(108, 200) == 324,
    "Reduced and large increased placement modifiers use the effective client range");
var veryRareRecipes = RuneMonolithCatalog.Instance.RecipesForReward("Very Rare Unique item", 1);
var rareRecipes = RuneMonolithCatalog.Instance.RecipesForReward("Rare Unique Item", 1);
Check(veryRareRecipes.Count == 1 && rareRecipes.Count == 1,
    "Reward descriptions with rarity markup match visible rare-unique panel rows");
Check(ExpeditionSpecialReward.Bonus("", "Very Rare [Rarity|Unique] item") == 5000 &&
    ExpeditionSpecialReward.Bonus("", "Rare [Rarity|Unique] Item") == 0 &&
    ExpeditionSpecialReward.Bonus("", "[Rarity|Unique] Helmet") == 0,
    "Only Very Rare Unique retains the special bonus; Rare Unique has no extra priority");
var specialOffers = new[] { marketOffers[1], veryRareRecipes[0] };
var specialChoice = ExpeditionRewardValue.Choose(specialOffers, weights, 9, 0, MarketPrice, 2.5);
Check(specialChoice.Reward == "Very Rare Unique item" && specialChoice.PriorityBonus == 5000 && specialChoice.Exalted == 0,
    "Unquoted Very Rare Unique outranks an ordinary two-divine reward without inventing a price");
var specialRows = new Poe2Runeforge.RuneReward[] {
    new(2, "Divine Orb", 0, 0, 100, 20), new(1, "Very Rare Unique item", 0, 20, 100, 20)
};
var specialPanel = RuneshapeRecommendation.Choose(specialRows, MarketPrice, weights,
    row => RuneMonolithCatalog.Instance.RecipesForReward(row.Name, row.Count), 2.5);
Check(specialPanel is { RowIndex: 1, PriorityBonus: 5000, Exalted: 0 },
    "Open panel applies the same special priority without requiring a market quote");
Check(!RuneshapeRecommendation.SuggestCorruption(specialPanel, 100000, false),
    "Rare-unique priority protects the remnant from corruption advice even with a high threshold");
var specialTarget = costly with { ValueEx = 0, RuneWeight = .5, PriorityBonus = 5000 };
var specialSnapshot = oneCharge with { Targets = new[] { opulent with { ValueEx = 200 }, specialTarget } };
var specialPlan = await ExpeditionPlanner.SolveAsync(specialSnapshot, null, priceCfg, radiusOverride: 12, rangeOverride: 90);
Check(specialPlan.Steps.Any(p => Vec.DistanceSquared(p.Grid, specialTarget.Grid) <= 144) && specialPlan.TotalMonolithEx == 0,
    "Route prioritizes the reachable Very Rare Unique target over ordinary priced loot");
var mapTransition = new MapVisibilityStabilizer();
Check(mapTransition.Update(true, 0) && mapTransition.Update(false, 20) && mapTransition.Update(true, 40),
    "An isolated hidden-map read cannot flash the world overlay");
Check(mapTransition.Update(false, 100) && !mapTransition.Update(false, 180),
    "Sustained map closing switches to world view after the short transition");
Check(!mapTransition.Update(true, 200) && !mapTransition.Update(false, 220),
    "An isolated visible-map read cannot flash the map overlay");
Check(!mapTransition.Update(true, 300) && mapTransition.Update(true, 380),
    "Sustained reopening restores the map overlay");
mapTransition.Reset();
Check(!mapTransition.Update(false, 0), "Changing area clears previous map visibility");
var avoidWeights = new Dictionary<string,double>(weights,StringComparer.OrdinalIgnoreCase) { ["Ward"]=-200 };
var avoidOffers = new RuneMonolithCatalog.Offer[] {
    new("Risky",1,2,"Opulent · Ward",""), new("Safe",1,2,"Power · Fire","")
};
double? AvoidPrice(string name) => name == "Risky" ? 100 : 10;
Check(ExpeditionRewardValue.Choose(avoidOffers,avoidWeights,2,0,AvoidPrice,1).Reward=="Safe",
    "Negative Ward weight penalizes the whole recipe even when Opulent is the best propagation candidate");
var forbidden = new HashSet<string>(StringComparer.OrdinalIgnoreCase) {"Ward"};
Check(ExpeditionRewardValue.Choose(avoidOffers,weights,2,0,_=>100000,1,forbidden).Reward=="Safe",
    "Explicit Ward blocking excludes a recipe regardless of its quoted value");
var avoidRows = avoidOffers.Select(o=>new Poe2Runeforge.RuneReward(o.Count,o.Name,0,0,1,1)).ToArray();
Check(RuneshapeRecommendation.Choose(avoidRows,AvoidPrice,avoidWeights,row=>avoidOffers.Where(o=>o.Name==row.Name).ToArray(),1)?.RowIndex==1,
    "Open-panel recommendation applies the same negative rune penalty");
var penalizedTarget = costly with { ValueEx=0,RuneWeight=.5,RunePenalty=200 };
Check(ExpeditionPlanner.Evaluate(oneCharge with {Targets=new[]{penalizedTarget}},null,priceCfg,new[]{b},12,90).TotalScore<0,
    "Catching a negatively weighted remnant subtracts score even when it was not selected as an objective");
var blockedTarget = costly with { Avoid=true,AvoidedRunes="Ward",PriorityBonus=5000 };
var blockedPlan = await ExpeditionPlanner.SolveAsync(oneCharge with {Targets=new[]{opulent,blockedTarget}},null,priceCfg,
    radiusOverride:12,rangeOverride:90);
Check(blockedPlan.WarningRemnants.Any(w=>w.Id==blockedTarget.Id) &&
    blockedPlan.Steps.All(p=>Vec.DistanceSquared(p.Grid,blockedTarget.Grid)>144),
    "Blocked runes exclude the remnant's blast area even when it has a special-reward priority");

var terrainBytes=Enumerable.Repeat((byte)1,40*30).ToArray();
for(int y=0;y<24;y++) terrainBytes[y*40+20]=0;
var detourTerrain=new Poe2Live.TerrainData(terrainBytes,40,30);
using(var shortLinks=new POE2Radar.Core.Pathfinding.ExpeditionTerrainLinks(detourTerrain,25))
    Check(shortLinks.Distance(new Vec(10,10),new Vec(28,10))>25,
        "A wall detour can exceed charge reach even when the straight chord is only 18 units");
using(var longLinks=new POE2Radar.Core.Pathfinding.ExpeditionTerrainLinks(detourTerrain,50)) {
    float travel=longLinks.Distance(new Vec(10,10),new Vec(28,10));
    var link=longLinks.Path(new Vec(10,10),new Vec(28,10));
    Check(travel>18 && travel<=50 && link.Count>2 && link.Any(p=>p.Y>=24),
        "Reachable links measure and expose the walkable path around the wall");
}
var cornerBytes=new byte[]{1,0,1,0,1,1,1,1,1};
using(var cornerLinks=new POE2Radar.Core.Pathfinding.ExpeditionTerrainLinks(new(cornerBytes,3,3),10))
    Check(float.IsPositiveInfinity(cornerLinks.Distance(new Vec(0,0),new Vec(1,1))),
        "A cable cannot cut diagonally through two blocked corners");
var charges=new ExpeditionExplosiveCounter();
Check(charges.Observe(15,0)==(15,true) && charges.Observe(12,3)==(15,true),
    "Placing charges does not change the verified total budget");
Check(charges.Observe(12,1)==(15,true) && charges.Observe(12,0)==(15,true) && charges.Observe(12,0)==(15,true),
    "Distant placed charges disappearing from the awake list cannot reduce the confirmed budget");
Check(charges.Observe(11,1)==(15,true) && charges.Observe(10,2)==(15,true) && charges.Observe(9,0)==(15,true),
    "Successive placements and fluctuating visible charge counts retain the same total");
Check(charges.Observe(13,1)==(15,true) && charges.Observe(15,0)==(15,true) && charges.Observe(15,0)==(15,true),
    "Removing charges restores the empty HUD budget without treating partial visibility as a reset");
Check(charges.Observe(5,0)==(15,false) && charges.Observe(5,0)==(5,true),
    "After removing all charges, two consistent lower HUD counts can confirm a changed empty budget");
Check(charges.Observe(8,0)==(5,false) && charges.Observe(8,0)==(8,true),
    "Increased charge budgets are also accepted after stable reads");
Check(!charges.Observe(-1,0).Verified,"An unreadable counter cannot approve a new route");
charges.Reset(); charges.Observe(15,0);
Check(charges.Observe(15,1)==(15,false) && charges.Observe(14,1)==(15,true),
    "An entity appearing before the HUD decrement cannot inflate the total or invalidate route geometry");
Check((snapshot with {TotalExplosives=15,RemainingExplosives=10,CounterVerified=true,PlacedExplosives=Array.Empty<POE2Radar.Core.Game.Vector3>()}).KnownPlacedCount==5,
    "The HUD preserves the known placed count even when all five charge entities are off screen");
Check(ExpeditionGeometry.ObserveCompleteRange(new[]{new POE2Radar.Core.Game.Vector3(),new POE2Radar.Core.Game.Vector3 {X=200*Poe2.WorldToGridRatio}},
    new uint[]{1,5},15,10,true,108)==108,
    "A partial view of two nonconsecutive bombs cannot inflate the observed link range");
var terrainTarget = opulent with { Grid=new Vec(28,10),RuneWeight=1,RuneSlots=3 };
var terrainSnapshot = snapshot with {DetonatorGrid=new Vec(10,10),Targets=new[]{terrainTarget},TotalExplosives=2,RemainingExplosives=2};
var terrainConfig = new ExpeditionPlanner.Config {MonolithBaseScore=10,SearchThreads=1,HighValueFirstSeeds=1,MaxSearchSeconds=1};
var terrainPlan = await ExpeditionPlanner.SolveAsync(terrainSnapshot,detourTerrain,terrainConfig,radiusOverride:2,rangeOverride:25);
Check(terrainPlan.Steps.Count<=2 && terrainPlan.Steps.Any(p=>Vec.DistanceSquared(p.Grid,terrainTarget.Grid)<=4) &&
    terrainPlan.Steps.All(p=>p.TravelDistance<=25 && p.LinkPath?.Count>=2),
    "The full planner allocates enough charges for a legal terrain detour within the live budget");
Check(terrainPlan.Steps.Any(p=>p.LinkPath?.Count>2),"The route exposes its terrain detour for both overlays");
var overlayLifetime = new OverlayFrameLifetime();
Check(!overlayLifetime.CanRetain(0),"No cached frame is displayed before a successful overlay draw");
overlayLifetime.Confirm(1000);
Check(overlayLifetime.CanRetain(1200) && overlayLifetime.CanRetain(1500),
    "Transient game, map or camera read failures preserve a recently drawn frame for at most 500 ms");
Check(!overlayLifetime.CanRetain(1501) && !overlayLifetime.CanRetain(1800),
    "Repeated failed reads cannot renew stale overlay coordinates");
overlayLifetime.Confirm(2000);
Check(overlayLifetime.CanRetain(2100),"A valid frame automatically restores continuity after a prolonged read outage");
overlayLifetime.Reset();
Check(!overlayLifetime.CanRetain(2101),"Losing game focus or confirming another area clears retained frames immediately");
var displayState = new RouteDisplayState();
displayState.Replace(terrainPlan);
displayState.Invalidate();
Check(ReferenceEquals(displayState.Plan,terrainPlan) && displayState.NeedsRecalculation,
    "Geometry or rune changes retain the drawn plan as an explicitly stale preview throughout recalculation");
displayState.Invalidate();
Check(ReferenceEquals(displayState.Plan,terrainPlan) && displayState.NeedsRecalculation,
    "Further discoveries or canceled recalculations cannot erase the existing preview");
var replacementPlan = terrainPlan with { TotalScore = terrainPlan.TotalScore + 1 };
displayState.Replace(replacementPlan);
Check(ReferenceEquals(displayState.Plan,replacementPlan) && !displayState.NeedsRecalculation,
    "A completed search atomically replaces the single preview with the new actionable route");
Check(!displayState.AllowsAutomaticRefresh(1) && !displayState.AllowsAutomaticRefresh(5) && displayState.AllowsAutomaticRefresh(0),
    "New loot or price observations cannot automatically replace a route once charge placement has begun");
displayState.Invalidate();
Check(displayState.AllowsAutomaticRefresh(5),
    "Actual corruption, geometry changes or an explicit recalculation can still replace the full route while charges are placed");
displayState.Clear();
Check(displayState.Plan is null && !displayState.NeedsRecalculation,
    "Explicit clear, detonation and area reset still remove the route and preview");
var crossingPoints = new[] {new Vec(50,50),new Vec(10,50),new Vec(50,10)};
var crossingTargets = crossingPoints.Select((p,i)=>opulent with {Id=(uint)(500+i),Grid=p,RuneName="",RuneWeight=0,RuneSlots=0}).ToArray();
var crossingSnapshot = snapshot with {DetonatorGrid=new Vec(10,10),Targets=crossingTargets,TotalExplosives=3,RemainingExplosives=3};
var refineConfig = new ExpeditionPlanner.Config {MonolithBaseScore=10,MaxSearchSeconds=1,SearchThreads=1};
var originalCrossing = ExpeditionPlanner.Evaluate(crossingSnapshot,null,refineConfig,crossingPoints,radiusOverride:2,rangeOverride:80);
var refinedCrossing = ExpeditionPlanner.RefineRoute(crossingSnapshot,null,refineConfig,crossingPoints,radiusOverride:2,rangeOverride:80);
Check(refinedCrossing.TotalScore>=originalCrossing.TotalScore-.000001 && refinedCrossing.Steps.Count==3 &&
    refinedCrossing.Steps.Sum(s=>s.TravelDistance)<originalCrossing.Steps.Sum(s=>s.TravelDistance)-20,
    "Reordering a crossing route shortens the cable by over 20 units without losing any target or score");
Check(crossingTargets.All(t=>refinedCrossing.Steps.Any(s=>Vec.DistanceSquared(s.Grid,t.Grid)<=4)),
    "Route shortening preserves every previously covered target");
var originalPriority = ExpeditionPlanner.Evaluate(bigFirst,null,cfg,new[]{b,a},radiusOverride:12,rangeOverride:90);
var refinedPriority = ExpeditionPlanner.RefineRoute(bigFirst,null,cfg,new[]{b,a},radiusOverride:12,rangeOverride:90);
Check(refinedPriority.TotalScore>=originalPriority.TotalScore-.000001,
    "Shorter links cannot sacrifice configured rune priority or large-remnant late bonuses");
var wallPoints = new[]{new Vec(10,25),new Vec(28,25),new Vec(28,10)};
var wallSnapshot = crossingSnapshot with {Targets=wallPoints.Select((p,i)=>crossingTargets[i] with {Grid=p}).ToArray()};
var refinedWall = ExpeditionPlanner.RefineRoute(wallSnapshot,detourTerrain,refineConfig,wallPoints,radiusOverride:2,rangeOverride:25);
Check(refinedWall.Steps.Count==3 && refinedWall.Steps.All(s=>s.LinkPath?.Count>=2 && s.TravelDistance<=25),
    "Reordering cannot replace a legal terrain detour with an unreachable straight shortcut");
bool invalidRefinementRejected=false;
try { ExpeditionPlanner.RefineRoute(crossingSnapshot,null,refineConfig,crossingPoints,radiusOverride:2,rangeOverride:30); }
catch(ArgumentException) { invalidRefinementRejected=true; }
Check(invalidRefinementRejected,"Refinement refuses an initial route containing an over-range cable");
Console.WriteLine($"Cabo no teste com cruzamento: {originalCrossing.Steps.Sum(s=>s.TravelDistance):0.##} -> {refinedCrossing.Steps.Sum(s=>s.TravelDistance):0.##}");
var currencyConfig = new ExpeditionPlanner.Config {MonolithBaseScore=10,MonolithExWeight=1,ChestCurrencyWeight=1,
    CurrencyTailMultiplier=3,RunicMonsterWeight=0,RunicMonsterLogbookWeight=0,MaxSearchSeconds=1,SearchThreads=1,HighValueFirstSeeds=1};
var tailMonolith = opulent with {Id=700,Grid=new Vec(50,10),RuneWeight=0,RuneName="",RuneSlots=0,ValueEx=100};
var tailChest = tailMonolith with {Id=701,Grid=new Vec(100,10),Kind=Poe2Expedition.TargetKind.ChestCurrency,ValueEx=0};
var currencySnapshot = snapshot with {DetonatorGrid=new Vec(10,10),TotalExplosives=2,RemainingExplosives=2,Targets=new[]{tailMonolith,tailChest}};
var tailPlan = await ExpeditionPlanner.SolveAsync(currencySnapshot,null,currencyConfig,radiusOverride:5,rangeOverride:60);
Check(tailPlan.Steps.Count==2 && tailPlan.Steps.Any(s=>Vec.DistanceSquared(s.Grid,tailMonolith.Grid)<=25) &&
    tailPlan.Steps.Any(s=>Vec.DistanceSquared(s.Grid,tailChest.Grid)<=25) && tailPlan.Steps.Any(s=>s.Note.Contains("Currency")),
    "After reaching a valuable monolith, spare explosives deliberately target currency chests and report them in the steps");
var closeChest = tailChest with {Grid=new Vec(20,10)};
var orderSnapshot = currencySnapshot with {Targets=new[]{tailMonolith,closeChest}};
var currencyAfter = ExpeditionPlanner.Evaluate(orderSnapshot,null,currencyConfig,new[]{tailMonolith.Grid,closeChest.Grid},radiusOverride:5,rangeOverride:60);
var currencyBefore = ExpeditionPlanner.Evaluate(orderSnapshot,null,currencyConfig,new[]{closeChest.Grid,tailMonolith.Grid},radiusOverride:5,rangeOverride:60);
Check(Math.Abs(currencyAfter.TotalScore-currencyBefore.TotalScore-2)<.000001,
    "The currency tail multiplier rewards collecting currency after the desired monolith, not before it");
var noMonoliths = currencySnapshot with {Targets=new[]{closeChest},TotalExplosives=1,RemainingExplosives=1};
Check((await ExpeditionPlanner.SolveAsync(noMonoliths,null,currencyConfig,radiusOverride:5,rangeOverride:60)).Steps.Any(s=>Vec.DistanceSquared(s.Grid,closeChest.Grid)<=25),
    "Currency remains an explicit search objective when no monoliths are left");
var rarityChest = tailChest with {Grid=new Vec(50,10)};
var raritySnapshot = currencySnapshot with {Targets=new[]{rarityChest},Remnants=Array.Empty<Poe2Expedition.Remnant>()};
var rarityPoints = new[]{new Vec(25,10),rarityChest.Grid};
double RarityScore(string? mod) => ExpeditionPlanner.Evaluate(raritySnapshot with {
    Remnants=mod is null ? Array.Empty<Poe2Expedition.Remnant>() : new[]{new Poe2Expedition.Remnant(800,new Vec(25,10),default,new[]{mod})}
},null,currencyConfig,rarityPoints,radiusOverride:5,rangeOverride:60).TotalScore;
Check(RarityScore("ExpeditionRelicUpsideItemRarityChest")>RarityScore(null) &&
    Math.Abs(RarityScore("ExpeditionRelicUpsideItemRarityMonster")-RarityScore(null))<.000001,
    "Chest rarity improves subsequent chest score while monster rarity never inflates chest rewards");
var lateRarity = raritySnapshot with {Remnants=new[]{new Poe2Expedition.Remnant(800,rarityPoints[0],default,new[]{"ExpeditionRelicUpsideItemRarityChest"})}};
Check(ExpeditionPlanner.Evaluate(lateRarity,null,currencyConfig,rarityPoints,radiusOverride:5,rangeOverride:60).TotalScore>
    ExpeditionPlanner.Evaluate(lateRarity,null,currencyConfig,rarityPoints.Reverse().ToArray(),radiusOverride:5,rangeOverride:60).TotalScore,
    "Rarity modifiers have value before affected loot and never retroactively improve earlier chests");
var legacyRarityProfile = new ExpeditionWeightProfile {Remnants=new() { ["Rarity"]=new(1,.75f) }};
Check(legacyRarityProfile.Remnant("RarityMonster").Increase==.75f && legacyRarityProfile.Remnant("RarityChest").Increase==.75f,
    "Existing customized rarity weights migrate to the new monster and chest categories");
var raritySearch = raritySnapshot with {Remnants=new[]{new Poe2Expedition.Remnant(800,new Vec(10,30),default,new[]{"ExpeditionRelicUpsideItemRarityChest"})},
    Targets=new[]{rarityChest with {Grid=new Vec(50,30)}}};
var rarityPlan = await ExpeditionPlanner.SolveAsync(raritySearch,null,currencyConfig,radiusOverride:5,rangeOverride:50);
Check(rarityPlan.Steps.Count==2 && rarityPlan.Steps[0].NewRemnants==1 && rarityPlan.Steps[1].Note.Contains("Currency"),
    "The search actively seeks a useful rarity buff before the currency chest instead of relying on a random walk");
Check(ExpeditionGoldSlots.Decode(new[]{1},7)==2 && ExpeditionGoldSlots.Decode(new[]{0,3},4)==9,
    "Live-validated crown indices decode separately from the anchor, including multiple gold slots");
Check(ExpeditionGoldSlots.Decode(new[]{4},4)==0 && ExpeditionGoldSlots.Decode(new[]{-1},4)==0 && ExpeditionGoldSlots.Decode(new[]{0,0},4)==0,
    "Invalid or duplicate propagation indices never create a guarantee");
var confirmedOffer=new RuneMonolithCatalog.Offer("Confirmed",1,4,"Power · Fire · Ward · Death","");
var confirmedRunes=ExpeditionRunePriority.Choose(new[]{confirmedOffer},weights,4,guaranteedMask:9);
Check(confirmedRunes.VerifiedSlot && confirmedRunes.GuaranteedNames=="Power + Death" && confirmedRunes.Weight==140 && confirmedRunes.PropagationRunes?.Count(r=>r.Probability>0)==2,
    "Both guaranteed runes receive their configured tier priority, excluding higher/lower runes outside the crowns");
var confirmedWard=ExpeditionRunePriority.Choose(new[]{new RuneMonolithCatalog.Offer("Avoid",1,2,"Ward · Opulent","")},weights,2,guaranteedMask:1);
Check(confirmedWard.VerifiedSlot && confirmedWard.Rune=="Ward" && confirmedWard.Weight==0,
    "A guaranteed negative rune is identified but never earns a positive propagation bonus");
var guaranteedOpulent=ExpeditionRunePriority.Choose(new[]{new RuneMonolithCatalog.Offer("Rich",1,2,"Fire · Opulent","")},weights,2,guaranteedMask:2);
Check(guaranteedOpulent.Weight==100 && guaranteedOpulent.Weight>confirmedRunes.PropagationRunes!.First(r=>r.Rune=="Power").Weight,
    "Guaranteed tiers keep Opulent above Power without restricting guarantees to Opulent alone");
var confirmedA=opulent with {RuneName="Power + Death",RuneWeight=420,RuneSlots=0,PropagationRunes=confirmedRunes.PropagationRunes};
var confirmedB=power with {RuneName="Death + Bond",RuneWeight=360,RuneSlots=0,PropagationRunes=new[]{new ExpeditionRunePriority.Contribution("Death",180),new ExpeditionRunePriority.Contribution("Bond",180)}};
var confirmedConfig=new ExpeditionPlanner.Config {MonolithBaseScore=0,RuneSlotScore=0,LateLargeSlotScore=0};
double ConfirmedScore(Poe2Expedition.Target second) => ExpeditionPlanner.Evaluate(snapshot with {Targets=new[]{confirmedA,second}},null,confirmedConfig,new[]{a,b},radiusOverride:12,rangeOverride:90).TotalScore;
Check(Math.Abs(ConfirmedScore(confirmedB)-ConfirmedScore(confirmedB with {RuneName="Bond",RuneWeight=180,PropagationRunes=new[]{new ExpeditionRunePriority.Contribution("Bond",180)}}))<.000001,
    "Overlapping multi-rune guarantees count each propagated rune once, never the combined label as a new rune");
var guaranteedRows=new[]{new Poe2Runeforge.RuneReward(1,"Confirmed",0,0,1,1,9)};
Check(RuneshapeRecommendation.Choose(guaranteedRows,null,weights,_=>new[]{confirmedOffer},0)?.GuaranteedRune==true,
    "The combinations panel applies the gold slots read directly from its recipe row");
var goodConfirmed=new RuneshapeRecommendation.Choice(0,0,1,Rune:"Opulent",RuneWeight:300,Score:300,GuaranteedRune:true,ConfiguredRuneWeight:100);
Check(!ExpeditionCorruption.Assess(goodConfirmed,4,2000,true,310,true).Suggest,
    "A valuable guaranteed rune is protected even when the reward is unpriced and the generic threshold is high");
Check(!ExpeditionCorruption.Assess(goodConfirmed with {RunePenalty=100,Score=200},4,30,false,310,true).Suggest,
    "A soft negative preference cannot force rerolling a still strongly positive guaranteed rune");
var weakChoice=new RuneshapeRecommendation.Choice(0,1,0,Rune:"Fire",RuneWeight:.5,Score:50,ConfiguredRuneWeight:1);
Check(ExpeditionCorruption.Assess(weakChoice,5,30,true,310,true).Suggest &&
    !ExpeditionCorruption.Assess(weakChoice,7,2000,true,310,true).Suggest,
    "Farming rules reroll weak small remnants while preserving large remnants for the end");
Check(!ExpeditionCorruption.Assess(weakChoice with {Exalted=310},4,2000,true,310,true).Suggest &&
    !ExpeditionCorruption.Assess(weakChoice with {PriorityBonus=5000},4,2000,true,310,true).Suggest,
    "One-divine rewards and Very Rare Unique priorities remain protected");
Check(!ExpeditionCorruption.Assess(weakChoice with {UnpricedCount=1},4,30,true,310,true).Suggest &&
    !ExpeditionCorruption.Assess(weakChoice with {UnknownRuneCount=1},4,30,false,310,true).Suggest,
    "Missing prices or ambiguous recipes delay corruption instead of inventing a favorable reroll");
Check(ExpeditionCorruption.Assess(null,4,30,true,310,true,allBlocked:true).Suggest,
    "All blocked combinations receive a reroll suggestion with an explicit reason");
Check(OverlayRouteWindow.Select(refinedCrossing.Steps,2,false).SequenceEqual(refinedCrossing.Steps) &&
    OverlayRouteWindow.Select(refinedCrossing.Steps,99,false).SequenceEqual(refinedCrossing.Steps) &&
    OverlayRouteWindow.Select(refinedCrossing.Steps,2,true).SequenceEqual(refinedCrossing.Steps),
    "Both overlay modes preserve the entire route, including after placing bombs");
var corruptedState=new Poe2Live.MonolithState(true,4,28,2,false,true,6,true,
    "Adaptive · Rebirth · Soul · Fire","4SlotSwiftAlloy1");
var lockedOffers=RuneMonolithCatalog.Instance.Offers(corruptedState,81);
Check(lockedOffers.Count==1 && lockedOffers[0].Name=="Swift Alloy" && lockedOffers[0].Runes==corruptedState.FixedRecipeRunes,
    "A corrupted remnant resolves its actual recipe ID and live rune sequence, including changed runes");
var fixedReward=ExpeditionRewardValue.Choose(lockedOffers,weights,4,0,name=>name=="Swift Alloy"?1:1000000,1,guaranteedMask:6);
Check(fixedReward.Reward=="Swift Alloy" && fixedReward.Exalted==1 && !fixedReward.Rune.Rune.Contains("Opulent"),
    "Unavailable higher-priced recipes and unforced runes cannot inflate a corrupted remnant's score");
Check(RuneMonolithCatalog.Instance.Offers(corruptedState with {FixedRecipeId="unknown-new-recipe"},81).Count==0 &&
    RuneMonolithCatalog.Instance.Offers(corruptedState with {FixedRecipeRunes=""},81).Count==0,
    "Unknown fixed recipes remain unknown instead of falling back to selectable alternatives");
Check(RuneMonolithCatalog.Instance.Offers(corruptedState with {IsCorrupted=false,AnchorIdx=7,AnchorPos=0},81).Count>1,
    "An ordinary selected recipe does not imply corruption or disable normal choices");
Check(!ExpeditionCorruption.Assess(weakChoice,4,30,false,310,true,alreadyCorrupted:true).Suggest &&
    !ExpeditionCorruption.Assess(null,4,30,false,310,false,allBlocked:true,alreadyCorrupted:true).Suggest,
    "Already-corrupted remnants never receive another corruption suggestion, even if blocked or temporarily unreadable");
double chance=.25;
double firstGain=RunePropagation.Marginal(0,chance);
double afterFirst=RunePropagation.After(0,chance);
double secondGain=RunePropagation.Marginal(afterFirst,chance);
Check(Math.Abs(firstGain-.25)<.000001 && Math.Abs(secondGain-.1875)<.000001 &&
    RunePropagation.Marginal(RunePropagation.After(afterFirst,1),chance)==0,
    "Probabilistic acquisition diminishes on repeats and a confirmed acquisition removes all later propagation weight");
Check(Math.Abs(4*RunePropagation.UnknownSlotsChance(1,4,.25)-1.25)<.000001,
    "The fallback models one base slot plus a 25 percent chance of one extra slot, not 25 percent per rune");
Check(confirmedRunes.PropagationRunes!.Where(r=>r.Probability>0).All(r=>r.Probability==1) &&
    confirmedRunes.PropagationRunes.Sum(r=>r.Probability)==2,
    "Two client-confirmed crowns are used directly without adding another random 25 percent bonus");
var powerOffer=new RuneMonolithCatalog.Offer("Power reward",1,2,"Fire · Power","");
var bondOffer=new RuneMonolithCatalog.Offer("Bond reward",1,2,"Fire · Bond","");
ExpeditionRewardValue.Choice Variant(RuneMonolithCatalog.Offer offer) => ExpeditionRewardValue.Choose(new[]{offer},weights,2,0,null,0,guaranteedMask:2);
var powerVariant=Variant(powerOffer);var bondVariant=Variant(bondOffer);
var firstPower=opulent with {RuneName="Power",RuneWeight=80,RuneSlots=0,PropagationRunes=powerVariant.Rune.PropagationRunes,RecipeChoices=new[]{powerVariant}};
var laterChoice=power with {RuneName="Power",RuneWeight=80,RuneSlots=0,PropagationRunes=powerVariant.Rune.PropagationRunes,RecipeChoices=new[]{powerVariant,bondVariant}};
var jointPlan=ExpeditionPlanner.Evaluate(snapshot with {Targets=new[]{firstPower,laterChoice}},null,confirmedConfig,new[]{a,b},radiusOverride:12,rangeOverride:90);
var secondDecision=jointPlan.Steps[1].Monoliths!.Single();
Check(secondDecision.Label.Contains("Bond reward") && secondDecision.PreviousRuneChances["Power"]==1 && secondDecision.RuneScore==60,
    "After Power is confirmed, joint route evaluation changes a selectable later recipe to a new Bond rune");
var jointRows=new[]{new Poe2Runeforge.RuneReward(1,"Power reward",0,0,1,1,2),new Poe2Runeforge.RuneReward(1,"Bond reward",0,0,1,1,2)};
Check(RuneshapeRecommendation.Choose(jointRows,null,weights,row=>new[]{row.Name=="Power reward"?powerOffer:bondOffer},0,
    previousChances:secondDecision.PreviousRuneChances)?.RowIndex==1,
    "The combinations panel uses the route's prior acquisition state when recommending the next recipe");
var lockedLater=laterChoice with {RecipeChoices=new[]{powerVariant}};
var forcedDuplicate=ExpeditionPlanner.Evaluate(snapshot with {Targets=new[]{firstPower,lockedLater}},null,confirmedConfig,new[]{a,b},radiusOverride:12,rangeOverride:90);
Check(forcedDuplicate.Steps[1].Monoliths!.Single().RuneScore==0,
    "A fixed duplicate recipe remains fixed and gains no repeated weight after its rune is guaranteed");
var uncertainFirst=firstPower with {RecipeChoices=null,PropagationRunes=new[]{new ExpeditionRunePriority.Contribution("Power",80,.25)},RuneWeight=20};
var uncertainSecond=uncertainFirst with {Id=power.Id,Grid=b};
var uncertainPlan=ExpeditionPlanner.Evaluate(snapshot with {Targets=new[]{uncertainFirst,uncertainSecond}},null,confirmedConfig,new[]{a,b},radiusOverride:12,rangeOverride:90);
Check(Math.Abs(uncertainPlan.Steps[1].Monoliths!.Single().RuneScore-15)<.000001,
    "An unconfirmed repeat uses the remaining failure probability instead of being falsely marked guaranteed");
Check(ExpeditionSpecialReward.Bonus("Rare Unique Item")==0 && ExpeditionSpecialReward.SecondaryValue("Rare Unique Item")==1 &&
    ExpeditionSpecialReward.SecondaryValue("Unique Belt")==1 && ExpeditionSpecialReward.SecondaryValue("5x Random Currency")==1 &&
    ExpeditionSpecialReward.Bonus("Very Rare Unique Item")==5000 && ExpeditionSpecialReward.SecondaryValue("Very Rare Unique Item")==0,
    "Rare Unique, Unique Belt and five random currency remain low-value opportunities; Very Rare Unique alone has super priority");
Console.WriteLine("Todos os testes passaram.");

Check(Poe2Expedition.CurrencyTierFromIcon("RewardChestCurrency")==Poe2Expedition.CurrencyChestTier.Normal &&
    Poe2Expedition.CurrencyTierFromIcon("RewardChestCurrencyRare")==Poe2Expedition.CurrencyChestTier.Gold &&
    Poe2Expedition.CurrencyTierFromIcon("RewardChestGenericRare")==Poe2Expedition.CurrencyChestTier.Unknown &&
    Poe2Expedition.CurrencyTierFromIcon(null)==Poe2Expedition.CurrencyChestTier.Unknown,
    "Currency quality uses exact icon IDs, rejects unrelated gold chests, and preserves unknown reads");
var goldConfig=new ExpeditionPlanner.Config {ChestCurrencyWeight=1,GoldCurrencyChestMultiplier=3,CurrencyTailMultiplier=1,ExplosiveCost=0};
var normalCurrency=chestNear with {ChestTier=Poe2Expedition.CurrencyChestTier.Normal};
var goldCurrency=normalCurrency with {ChestTier=Poe2Expedition.CurrencyChestTier.Gold};
var unknownCurrency=normalCurrency with {ChestTier=Poe2Expedition.CurrencyChestTier.Unknown};
double ChestScore(Poe2Expedition.Target target,ExpeditionPlanner.Config config) => ExpeditionPlanner.Evaluate(
    onlyChest with {Targets=new[]{target}},null,config,new[]{b},radiusOverride:12,rangeOverride:90).TotalScore;
Check(Math.Abs(ChestScore(goldCurrency,goldConfig)-3*ChestScore(normalCurrency,goldConfig))<.000001 &&
    ChestScore(unknownCurrency,goldConfig)==ChestScore(normalCurrency,goldConfig),
    "Gold currency has three times the configured priority; unknown quality never invents a gold bonus");
Check(ChestScore(goldCurrency,new ExpeditionPlanner.Config {ChestCurrencyWeight=1,GoldCurrencyChestMultiplier=3,CurrencyTailMultiplier=3,ExplosiveCost=0})==3*ChestScore(goldCurrency,goldConfig),
    "Gold priority composes with currency tail weighting without changing normal chest scores");
var goldStep=ExpeditionPlanner.Evaluate(onlyChest with {Targets=new[]{goldCurrency}},null,goldConfig,new[]{b},radiusOverride:12,rangeOverride:90);
Check(goldStep.Steps[0].Note.Contains("dourados"),"Route details distinguish golden currency chests");
var oldWeightProfile=System.Text.Json.JsonSerializer.Deserialize<ExpeditionWeightProfile>("{\"CurrencyChest\":2}")!;
Check(oldWeightProfile.GoldCurrencyChestMultiplier==3 && oldWeightProfile.CurrencyChest==2 &&
    oldWeightProfile.ToConfig(new HashSet<string>(),5,0).GoldCurrencyChestMultiplier==3,
    "Existing profiles keep their base weights and receive the new gold default");

Poe2Live.EntityDot ExpeditionEntity(uint id,Vec grid,string kind,bool completed=false) => new(
    id,(nint)(0x10000+id),grid,default,default,"Metadata/MiscellaneousObjects/Expedition/"+kind,
    0,0,true,0,Poe2Live.Rarity.NonMonster,false,completed);
var encounterGroups=new ExpeditionEncounters();
var detA=ExpeditionEntity(3001,new Vec(100,100),"ExpeditionDetonator");
var detB=ExpeditionEntity(3002,new Vec(500,100),"ExpeditionDetonator");
var markerA=ExpeditionEntity(3011,new Vec(150,100),"ExpeditionMarker");
var markerB=ExpeditionEntity(3012,new Vec(450,100),"ExpeditionMarker");
var middle=ExpeditionEntity(3013,new Vec(300,100),"ExpeditionRelic");
var chargeA=ExpeditionEntity(3021,new Vec(140,110),"ExpeditionExplosive");
var chargeB=ExpeditionEntity(3022,new Vec(460,110),"ExpeditionExplosive");
var groupEntities=new[]{detA,detB,markerA,markerB,middle,chargeA,chargeB};
encounterGroups.Update(groupEntities);
var groupA=encounterGroups.Filter(groupEntities,detA.Id);
var groupB=encounterGroups.Filter(groupEntities,detB.Id);
Check(encounterGroups.Count==2 && groupA.Select(e=>e.Id).Order().SequenceEqual(new[]{detA.Id,markerA.Id,chargeA.Id}.Order()) &&
    groupB.Select(e=>e.Id).Order().SequenceEqual(new[]{detB.Id,markerB.Id,chargeB.Id}.Order()),
    "Two expeditions in one map keep distinct detonators, loot and placed explosives; ambiguous boundary is excluded");
Check(encounterGroups.Select(new Vec(110,100),0,false)==detA.Id &&
    encounterGroups.Select(new Vec(490,100),detA.Id,false)==detB.Id &&
    encounterGroups.Select(new Vec(305,100),detA.Id,false)==detA.Id,
    "Encounter selection follows proximity with hysteresis at the boundary");
Check(encounterGroups.Select(new Vec(490,100),detA.Id,true)==detA.Id,
    "Placing explosives locks the current encounter instead of mixing another counter or route");
encounterGroups.Complete(detA.Id);
encounterGroups.Update(new[]{detA,detB});
Check(encounterGroups.IsCompleted(detA.Id) && !encounterGroups.IsCompleted(detB.Id) &&
    encounterGroups.Select(new Vec(490,100),detA.Id,true)==detB.Id,
    "Detonating the first encounter stays completed and does not block the second in the same map");
Check(encounterGroups.Filter(new[]{markerB},detB.Id).Any(e=>e.Id==detB.Id),
    "A discovered detonator retains encounter identity through temporary entity streaming gaps");
var discoveryGroups=new ExpeditionEncounters();
discoveryGroups.Update(new[]{detA,markerB});
Check(discoveryGroups.Owns(detA.Id,markerB.Id) && discoveryGroups.Update(new[]{detB}) &&
    !discoveryGroups.Owns(detA.Id,markerB.Id) && discoveryGroups.Owns(detB.Id,markerB.Id),
    "Discovering another detonator revises spatial ownership and invalidates stale encounter plans");
encounterGroups.Clear();
Check(encounterGroups.Count==0 && encounterGroups.Select(new Vec(100,100),0,false)==0,
    "Changing map clears all encounter identities and completion state");
Check(Poe2Expedition.IsPreparingExpedition(true,false,5,5,0) &&
    !Poe2Expedition.IsPreparingExpedition(true,true,5,5,0) &&
    !Poe2Expedition.IsPreparingExpedition(true,false,5,-1,0),
    "Map expeditions enter automatic planning without a logbook; detonated or unconfirmed counters stay gated");
var mapRunic=chestNear with {Kind=Poe2Expedition.TargetKind.RunicMonster,Grid=b};
var mapSnapshot=onlyChest with {IsLogbook=false,Targets=new[]{mapRunic}};
var mapConfig=new ExpeditionPlanner.Config {RunicMonsterWeight=2,RunicMonsterLogbookWeight=8,ExplosiveCost=0};
Check(ExpeditionPlanner.Evaluate(mapSnapshot,null,mapConfig,new[]{b},radiusOverride:12,rangeOverride:90).TotalScore==2 &&
    ExpeditionPlanner.Evaluate(mapSnapshot with {IsLogbook=true},null,mapConfig,new[]{b},radiusOverride:12,rangeOverride:90).TotalScore==8,
    "Map and Grand expeditions use their respective runic monster weights");

var mapBuffSnapshot=raritySnapshot with {IsLogbook=false,Remnants=new[]{
    new Poe2Expedition.Remnant(810,rarityPoints[0],default,new[]{"ExpeditionRelicUpsideItemRarityChest"})}};
Check(ExpeditionPlanner.Evaluate(mapBuffSnapshot,null,currencyConfig,rarityPoints,radiusOverride:5,rangeOverride:60).TotalScore >
    ExpeditionPlanner.Evaluate(mapBuffSnapshot,null,currencyConfig,rarityPoints.Reverse().ToArray(),radiusOverride:5,rangeOverride:60).TotalScore,
    "Ordinary map remnants improve subsequent loot, so beneficial remnants can precede currency chests");
var mapDanger=mapSnapshot with {Remnants=new[]{new Poe2Expedition.Remnant(811,b,default,new[]{"ExpeditionRelicDownsideImmuneFireDamage"})}};
var mapDangerConfig=new ExpeditionPlanner.Config {WarnKeys=new HashSet<string>{"ImmuneFire"},RunicMonsterWeight=2};
Check(ExpeditionPlanner.Evaluate(mapDanger,null,mapDangerConfig,new[]{b},radiusOverride:12,rangeOverride:90).TotalWarningsHit==1,
    "Selected build immunities remain dangerous in ordinary map expeditions");
