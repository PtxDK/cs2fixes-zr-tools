namespace Nvm.ZRTools;

public static class RouteLadderMarker
{
    public readonly record struct Line(float X1, float Y1, float Z1, float X2, float Y2, float Z2);

    public static Line[] Lines(float x, float y, float z, float yaw)
    {
        float angle = (float.IsFinite(yaw) ? yaw : 0) * MathF.PI / 180,
            sideX = -MathF.Sin(angle) * 8,
            sideY = MathF.Cos(angle) * 8;
        var lines = new List<Line>
        {
            new(x - sideX, y - sideY, z, x - sideX, y - sideY, z + 28),
            new(x + sideX, y + sideY, z, x + sideX, y + sideY, z + 28),
        };
        foreach (float height in new[] { 5f, 11, 17, 23 })
            lines.Add(new(x - sideX, y - sideY, z + height, x + sideX, y + sideY, z + height));
        return lines.ToArray();
    }
}
