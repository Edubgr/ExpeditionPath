using System.Collections.Concurrent;
using System.Numerics;
using POE2Radar.Core.Game;

namespace POE2Radar.Core.Pathfinding;

/// <summary>Validates charge links using the length of a walkable detour, not the straight chord.</summary>
public sealed class ExpeditionTerrainLinks : IDisposable
{
    readonly Poe2Live.TerrainData terrain;
    readonly float maximum;
    readonly int side, margin;
    readonly ThreadLocal<AStar> search;
    readonly ConcurrentDictionary<(System.Numerics.Vector2, System.Numerics.Vector2), float> distances = new();
    public Func<bool>? Stop { get; set; }

    public ExpeditionTerrainLinks(Poe2Live.TerrainData terrain, float maximum)
    {
        this.terrain = terrain; this.maximum = maximum;
        margin = (int)MathF.Ceiling(maximum) + 3; side = margin * 2 + 1;
        search = new(() => new AStar(side, side));
    }

    bool Walkable(int x, int y) => x >= 0 && y >= 0 && x < terrain.Width && y < terrain.Height &&
        (long)y * terrain.Width + x < terrain.Walkable.Length && terrain.Walkable[y * terrain.Width + x] != 0;

    bool Clear(System.Numerics.Vector2 a, System.Numerics.Vector2 b)
    {
        int n = Math.Max(1, (int)MathF.Ceiling(System.Numerics.Vector2.Distance(a,b) * 2));
        int px = (int)MathF.Floor(a.X), py = (int)MathF.Floor(a.Y);
        for (int i = 0; i <= n; i++)
        {
            var p = System.Numerics.Vector2.Lerp(a,b,i/(float)n);
            int x = (int)MathF.Floor(p.X), y = (int)MathF.Floor(p.Y);
            if (!Walkable(x,y) || x != px && y != py && (!Walkable(px,y) || !Walkable(x,py))) return false;
            px=x; py=y;
        }
        return true;
    }

    public float Distance(System.Numerics.Vector2 a, System.Numerics.Vector2 b)
    {
        if (!float.IsFinite(a.X+a.Y+b.X+b.Y)) return float.PositiveInfinity;
        if (System.Numerics.Vector2.DistanceSquared(a,b) > maximum * maximum) return float.PositiveInfinity;
        var key = a.X < b.X || a.X == b.X && a.Y <= b.Y ? (a,b) : (b,a);
        if (distances.TryGetValue(key, out var cached)) return cached;
        if (Stop?.Invoke() == true) return float.PositiveInfinity;
        return distances.GetOrAdd(key, pair => Measure(pair.Item1, pair.Item2, out _));
    }

    public IReadOnlyList<System.Numerics.Vector2> Path(System.Numerics.Vector2 a, System.Numerics.Vector2 b)
    {
        bool forward = a.X < b.X || a.X == b.X && a.Y <= b.Y;
        float length = Measure(forward ? a : b,forward ? b : a,out var path);
        return length <= maximum ? forward ? path : path.Reverse().ToArray() : Array.Empty<System.Numerics.Vector2>();
    }

    float Measure(System.Numerics.Vector2 a, System.Numerics.Vector2 b, out IReadOnlyList<System.Numerics.Vector2> result)
    {
        result = Array.Empty<System.Numerics.Vector2>();
        if (System.Numerics.Vector2.DistanceSquared(a,b) > maximum * maximum) return float.PositiveInfinity;
        if (Clear(a,b)) { result = new[] { a,b }; return System.Numerics.Vector2.Distance(a,b); }
        int originX = (int)MathF.Floor(a.X)-margin, originY = (int)MathF.Floor(a.Y)-margin;
        var cells = new Window(this,originX,originY,side);
        var path = search.Value!.FindPath(cells,
            new((int)MathF.Floor(a.X)-originX,(int)MathF.Floor(a.Y)-originY),
            new((int)MathF.Floor(b.X)-originX,(int)MathF.Floor(b.Y)-originY),
            maxNodes: 20000, flatCost: true, maxCost: maximum * 1.12f + 2,
            preventCornerCutting: true, snapRadius: 0);
        if (!path.Found) return float.PositiveInfinity;
        var raw = new List<System.Numerics.Vector2> { a };
        raw.AddRange(path.Cells.Select(p => new System.Numerics.Vector2(p.X+originX,p.Y+originY)));
        raw.Add(b);
        var smooth = new List<System.Numerics.Vector2> { a };
        int current = 0;
        while (current < raw.Count-1)
        {
            int next = current+1;
            for (int i = raw.Count-1; i > current+1; i--) if (Clear(raw[current],raw[i])) { next=i; break; }
            smooth.Add(raw[next]); current=next;
        }
        float distance = 0;
        for (int i=1;i<smooth.Count;i++) distance += System.Numerics.Vector2.Distance(smooth[i-1],smooth[i]);
        result = smooth;
        return distance;
    }

    sealed class Window(ExpeditionTerrainLinks owner, int x, int y, int size) : ICellReader
    {
        public int Width => size; public int Height => size;
        public int Read(int cx,int cy) => cx>=0&&cy>=0&&cx<size&&cy<size&&owner.Walkable(x+cx,y+cy) ? 1 : 0;
    }

    public void Dispose() { search.Dispose(); distances.Clear(); }
}
