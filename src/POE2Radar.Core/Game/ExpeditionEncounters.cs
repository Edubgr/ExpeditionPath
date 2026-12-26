using Vec = System.Numerics.Vector2;

namespace POE2Radar.Core.Game;

/// <summary>Area-local encounter identities. Ownership is a spatial estimate from discovered
/// detonators, not a native encounter link. Equidistant entities are left unassigned.</summary>
public sealed class ExpeditionEncounters
{
    readonly Dictionary<uint,Poe2Live.EntityDot> detonators = new();
    readonly Dictionary<uint,Vec> positions = new();
    public int Count => detonators.Count;
    public void Clear() { detonators.Clear(); positions.Clear(); }
    public bool IsCompleted(uint id) => detonators.TryGetValue(id,out var d) && d.IconComplete;
    public void Complete(uint id)
    {
        if(detonators.TryGetValue(id,out var d))detonators[id]=d with {IconComplete=true};
    }
    public bool Update(IReadOnlyList<Poe2Live.EntityDot> entities)
    {
        var previous=positions.ToDictionary(p=>p.Key,p=>Owner(p.Value));
        foreach(var e in entities)
        {
            if(!float.IsFinite(e.Grid.X)||!float.IsFinite(e.Grid.Y))continue;
            positions[e.Id]=e.Grid;
            if(e.Metadata.EndsWith("/ExpeditionDetonator",StringComparison.Ordinal))
                detonators[e.Id]=e with {IconComplete=e.IconComplete||IsCompleted(e.Id)};
        }
        return previous.Any(p=>p.Value!=0 && p.Value!=Owner(positions[p.Key]));
    }
    public uint Owner(Vec position)
    {
        uint best=0; float first=float.PositiveInfinity,second=float.PositiveInfinity;
        foreach(var d in detonators.Values)
        {
            float distance=Vec.Distance(position,d.Grid);
            if(distance<first) {second=first;first=distance;best=d.Id;}
            else if(distance<second)second=distance;
        }
        return second-first<=1 ? 0 : best;
    }
    public bool Owns(uint encounter,uint entity) => positions.TryGetValue(entity,out var p) && Owner(p)==encounter;
    public uint Select(Vec player,uint current,bool placing)
    {
        if(!float.IsFinite(player.X)||!float.IsFinite(player.Y))return current;
        if(detonators.TryGetValue(current,out var active) && placing && !active.IconComplete)return current;
        var nearest=detonators.Values.OrderBy(d=>Vec.DistanceSquared(d.Grid,player)).ThenBy(d=>d.Id).FirstOrDefault();
        if(nearest.Id==0)return current;
        // Avoid changing the overlay when walking near the boundary between encounters.
        if(active.Id!=0 && nearest.Id!=current &&
            Vec.Distance(nearest.Grid,player)+30>=Vec.Distance(active.Grid,player))return current;
        return nearest.Id;
    }
    public IReadOnlyList<Poe2Live.EntityDot> Filter(IReadOnlyList<Poe2Live.EntityDot> entities,uint encounter)
    {
        if(!detonators.TryGetValue(encounter,out var d))return Array.Empty<Poe2Live.EntityDot>();
        return entities.Where(e=>e.Id!=encounter && Owns(encounter,e.Id)).Append(d).ToArray();
    }
}
