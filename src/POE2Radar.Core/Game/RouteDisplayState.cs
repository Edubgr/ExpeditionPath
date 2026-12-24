namespace POE2Radar.Core.Game;

/// <summary>Keeps one visible plan during recalculation; only a completed replacement clears the preview notice.</summary>
public sealed class RouteDisplayState
{
    public ExpeditionPlanner.PlanResult? Plan { get; private set; }
    public bool NeedsRecalculation { get; private set; }
    public bool AllowsAutomaticRefresh(int placedExplosives) => Plan is null || NeedsRecalculation || placedExplosives == 0;
    public void Invalidate() => NeedsRecalculation = Plan is not null;
    public void Replace(ExpeditionPlanner.PlanResult plan) { Plan = plan; NeedsRecalculation = false; }
    public void Clear() { Plan = null; NeedsRecalculation = false; }
}
