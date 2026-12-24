namespace POE2Radar.Core.Game;

/// <summary>Validated indices of the gold propagation slots, distinct from the pre-inscribed anchor.</summary>
public static class ExpeditionGoldSlots
{
    public static ushort Decode(IEnumerable<int> indices, int holes)
    {
        if(holes is <1 or >16) return 0;
        ushort mask=0;
        foreach(int index in indices)
        {
            if(index<0 || index>=holes || (mask&(1<<index))!=0) return 0;
            mask|=(ushort)(1<<index);
        }
        return mask;
    }

    internal static ushort Read(MemoryReader reader,nint address,int holes)
    {
        if(!reader.TryReadStruct<StdVector>(address,out var vector))return 0;
        long bytes=(long)vector.Last-vector.First;
        if(vector.First<0x10000 || vector.Last>vector.End || bytes<=0 || bytes%4!=0 || bytes>holes*4)return 0;
        var data=new byte[(int)bytes];
        if(reader.TryReadBytes(vector.First,data)!=data.Length ||
            !reader.TryReadStruct<StdVector>(address,out var after) || after.First!=vector.First || after.Last!=vector.Last)return 0;
        return Decode(Enumerable.Range(0,data.Length/4).Select(i=>BitConverter.ToInt32(data,i*4)),holes);
    }
}
