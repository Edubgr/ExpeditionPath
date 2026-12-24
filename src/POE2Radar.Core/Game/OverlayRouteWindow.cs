namespace POE2Radar.Core.Game;

public static class OverlayRouteWindow
{
    public static IReadOnlyList<ExpeditionPlanner.PlannedStep> Select(IReadOnlyList<ExpeditionPlanner.PlannedStep> steps,
        int nextStep, bool detailed) => detailed ? steps : steps.Where(s=>s.Index>=Math.Max(1,nextStep)).Take(3).ToArray();
}
