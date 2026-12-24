namespace POE2Radar.Core.Game;

public static class ExpeditionGeometry
{
    public static float ObserveCompleteRange(IReadOnlyList<Vector3> placed, IReadOnlyList<uint>? ids,
        int total, int remaining, bool verified, float previous)
    {
        if (!verified || remaining < 0 || remaining > total || placed.Count != total - remaining) return previous;
        return ObserveOrderedRange(placed, ids, previous);
    }

    public static float ObserveOrderedRange(IReadOnlyList<Vector3> placed, IReadOnlyList<uint>? ids, float previous)
    {
        if (ids is null || ids.Count != placed.Count || ids.Any(id => id == 0) || ids.Distinct().Count() != ids.Count)
            return ObserveRange(placed, previous);
        var order = Enumerable.Range(0, placed.Count).OrderBy(i => ids[i]).ToArray();
        for (int i = 1; i < order.Length; i++)
            previous = ObserveRange(new[] { placed[order[i - 1]], placed[order[i]] }, previous);
        return previous;
    }

    /// <summary>Two placed charges prove a legal segment; never extrapolate beyond that observation.</summary>
    public static float ObserveRange(IReadOnlyList<Vector3> placed, float previous)
    {
        if (placed.Count != 2) return previous;
        float dx = (placed[1].X - placed[0].X) / Poe2.WorldToGridRatio;
        float dy = (placed[1].Y - placed[0].Y) / Poe2.WorldToGridRatio;
        float distance = MathF.Sqrt(dx * dx + dy * dy);
        if (!float.IsFinite(distance) || distance < 1 || distance > 300) return previous;
        return MathF.Max(previous, MathF.Floor(distance * 100) / 100 - .01f);
    }
}
