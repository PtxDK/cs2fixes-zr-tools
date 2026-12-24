namespace Nvm.ZRTools;

public static class RouteConnection
{
    public static RouteLadderMarker.Line? Between(float x, float y, float z, float tx, float ty, float tz)
    {
        float dx = tx - x,
            dy = ty - y,
            dz = tz - z,
            length = MathF.Sqrt(dx * dx + dy * dy + dz * dz);
        if (!float.IsFinite(length) || length < 8)
            return null;
        float gap = MathF.Min(16, length * .2f),
            factor = gap / length;
        return new(
            x + dx * factor,
            y + dy * factor,
            z + 12 + dz * factor,
            tx - dx * factor,
            ty - dy * factor,
            tz + 12 - dz * factor
        );
    }
}
