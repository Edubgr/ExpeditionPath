using Vec2 = System.Numerics.Vector2;

namespace POE2Radar.Core.Game;

public static class WorldProjection
{
    public static bool TryProject(Vector3 world, ReadOnlySpan<float> matrix, float width, float height, out Vec2 screen)
    {
        screen = default;
        if (matrix.Length != 16 || width <= 0 || height <= 0) return false;
        float w = world.X * matrix[3] + world.Y * matrix[7] + world.Z * matrix[11] + matrix[15];
        if (!float.IsFinite(w) || w <= .0001f) return false;
        float x = world.X * matrix[0] + world.Y * matrix[4] + world.Z * matrix[8] + matrix[12];
        float y = world.X * matrix[1] + world.Y * matrix[5] + world.Z * matrix[9] + matrix[13];
        screen = new((x / w * .5f + .5f) * width, (.5f - y / w * .5f) * height);
        return float.IsFinite(screen.X) && float.IsFinite(screen.Y);
    }
}
