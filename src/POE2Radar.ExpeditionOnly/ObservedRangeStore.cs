using System.Text.Json;

namespace POE2Radar.ExpeditionOnly;

internal static class ObservedRangeStore
{
    static readonly string path = System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "ExpeditionPather", "observed_ranges.json");
    public static float Load(string key)
    {
        try
        {
            float value = Read().GetValueOrDefault(key);
            return float.IsFinite(value) && value is > 0 and <= 300 ? value : 0;
        }
        catch { return 0; }
    }
    public static void Save(string key, float range)
    {
        try
        {
            var ranges = Read(); ranges[key] = range;
            Directory.CreateDirectory(System.IO.Path.GetDirectoryName(path)!);
            File.WriteAllText(path, JsonSerializer.Serialize(ranges));
        }
        catch (Exception ex) { AppDiagnostics.Write("range-store", ex.Message); }
    }
    static Dictionary<string, float> Read() => File.Exists(path)
        ? JsonSerializer.Deserialize<Dictionary<string, float>>(File.ReadAllText(path)) ?? new() : new();
}
