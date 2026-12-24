namespace POE2Radar.Core.Game;

/// <summary>Visible entities are a partial view: once placement begins, they cannot redefine the known budget.</summary>
public sealed class ExpeditionExplosiveCounter
{
    int total, pending = -1, pendingReads;
    bool placing;
    int clearReads;
    public void Reset() { total=0; pending=-1; pendingReads=0; placing=false; clearReads=0; }
    public (int Total, bool Verified) Observe(int remaining, int placed)
    {
        if (remaining < 0 || remaining > 99 || placed < 0 || remaining+placed > 99) return (total,false);
        if (total > 0 && placed > 0) placing = true;
        if (placing)
        {
            if (remaining == total && placed == 0)
            {
                if (++clearReads >= 2) placing = false;
                pending=-1; pendingReads=0;
                return (total,true);
            }
            clearReads=0;
            // A higher remaining count with no visible charges can confirm a new empty budget.
            if (remaining > total && placed == 0)
            {
                if (pending != remaining) { pending=remaining; pendingReads=1; } else pendingReads++;
                if (pendingReads >= 2) { total=remaining; pending=-1; pendingReads=0; placing=false; }
                return (total,total==remaining);
            }
            pending=-1; pendingReads=0;
            // Fewer visible charges do not mean fewer placed charges. HUD and entity updates may also arrive out of order.
            return (total,remaining<=total && placed<=total-remaining);
        }
        int next = remaining+placed;
        if (total == 0 || total == next) { total=next; pending=-1; pendingReads=0; placing=placed>0; return (total,true); }
        if (pending != next) { pending=next; pendingReads=1; }
        else pendingReads++;
        if (pendingReads >= 2) { total=next; pending=-1; pendingReads=0; }
        return (total,total==next);
    }
}
