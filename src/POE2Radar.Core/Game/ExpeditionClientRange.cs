namespace POE2Radar.Core.Game;

/// <summary>Reads the area's range modifier and mirrors the client's placement-range calculation.
/// The area-stat offset, stat id and both base ranges are recovered from the validated client code.</summary>
public sealed class ExpeditionClientRange
{
    public sealed record Parameters(int AreaStatsOffset, int StatId, int GrandBase, int RegularBase);
    public sealed record Range(float Maximum, int ModifierPercent, bool GrandExpedition);
    readonly MemoryReader reader;
    readonly Parameters parameters;
    public Parameters Configuration => parameters;

    ExpeditionClientRange(MemoryReader reader, Parameters parameters)
    { this.reader = reader; this.parameters = parameters; }

    static readonly byte?[] Pattern = [
        0x48,0x8D,0x8E,null,null,null,null,0xBA,null,null,null,null,0xE8,null,null,null,null,
        0x8D,0x48,0x64,0x6B,0xD1,null,0x83,0xC0,0x64,0x6B,0xC8,null,0x84,0xDB,0x0F,0x45,0xCA
    ];

    public static ExpeditionClientRange? Resolve(ProcessHandle process, MemoryReader reader)
    {
        var found = new HashSet<Parameters>();
        foreach (var (_, bytes) in AobScanner.ReadExecutableSections(process, reader))
        foreach (int offset in AobScanner.FindPattern(bytes, Pattern))
        {
            var code = bytes.AsSpan(offset, Pattern.Length);
            int statsOffset = BitConverter.ToInt32(code.Slice(3, 4)) + 8;
            int statId = BitConverter.ToInt32(code.Slice(8, 4));
            int grand = code[22], regular = code[28];
            if (statsOffset is >= 0x100 and <= 0x300 && statId is > 0 and < 100000 &&
                regular is >= 30 and <= 200 && grand >= regular && grand <= 250)
                found.Add(new(statsOffset, statId, grand, regular));
        }
        return found.Count == 1 ? new(reader, found.Single()) : null;
    }

    public static int Calculate(int baseRange, int modifierPercent) =>
        checked((int)((long)baseRange * (100 + (long)modifierPercent) / 100));

    public bool TryRead(nint area, out Range range)
    {
        range = new(0, 0, false);
        if (!reader.TryReadStruct<nint>(area + Poe2.AreaInstance.AreaInfoPtr, out var row) || row < 0x10000 ||
            !reader.TryReadStruct<int>(row + 0x1B4, out var kind) ||
            !reader.TryReadStruct<ushort>(row + 0x2A, out var flags)) return false;
        bool grand = kind is 28 or 39 || flags == 0x1C03;
        if (!reader.TryReadStruct<StdVector>(area + parameters.AreaStatsOffset, out var stats)) return false;
        long span = (long)stats.Last - stats.First;
        if (span < 0 || span % 8 != 0 || span > 32768 || stats.Last > stats.End ||
            span > 0 && stats.First < 0x10000) return false;
        int modifier = 0;
        if (span > 0)
        {
            var data = new byte[(int)span];
            if (reader.TryReadBytes(stats.First, data) != data.Length) return false;
            int previousKey = 0;
            for (int at = 0; at < data.Length; at += 8)
            {
                int key = BitConverter.ToInt32(data, at);
                if (key <= previousKey || key > 100000) return false;
                previousKey = key;
                if (key == parameters.StatId) modifier = BitConverter.ToInt32(data, at + 4);
            }
        }
        if (modifier < -99 || modifier > 1000) return false;
        int maximum = Calculate(grand ? parameters.GrandBase : parameters.RegularBase, modifier);
        if (maximum is < 1 or > 2000) return false;
        range = new(maximum, modifier, grand);
        return true;
    }
}
