namespace POE2Radar.Core.Game;

/// <summary>Accepts a changed HUD total after two consistent reads, including decreases.</summary>
public sealed class ExpeditionExplosiveCounter
{
    int total, pending = -1, pendingReads;
    public void Reset() { total=0; pending=-1; pendingReads=0; }
    public (int Total, bool Verified) Observe(int remaining, int placed)
    {
        if (remaining < 0 || remaining > 99 || placed < 0 || remaining+placed > 99) return (total,false);
        int next = remaining+placed;
        if (total == 0 || total == next) { total=next; pending=-1; pendingReads=0; return (total,true); }
        if (pending != next) { pending=next; pendingReads=1; }
        else pendingReads++;
        if (pendingReads >= 2) { total=next; pending=-1; pendingReads=0; }
        return (total,total==next);
    }
}
