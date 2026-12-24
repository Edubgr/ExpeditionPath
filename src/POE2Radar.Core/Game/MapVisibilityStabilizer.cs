namespace POE2Radar.Core.Game;

/// <summary>Rejects isolated visibility reads while the game's map UI is transitioning.</summary>
public sealed class MapVisibilityStabilizer
{
    bool initialized, visible, pending;
    long pendingSince;
    public void Reset() => initialized = false;

    public bool Update(bool observed, long now)
    {
        if (!initialized)
        {
            initialized = true; visible = pending = observed; pendingSince = now;
            return visible;
        }
        if (observed == visible) { pending = observed; pendingSince = now; return visible; }
        if (pending != observed) { pending = observed; pendingSince = now; }
        else if (now - pendingSince >= 65) visible = observed;
        return visible;
    }
}
