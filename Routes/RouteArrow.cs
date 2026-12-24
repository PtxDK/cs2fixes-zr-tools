namespace Nvm.ZRTools;

public static class RouteArrow
{
    public readonly record struct Line(float X1, float Y1, float X2, float Y2, float Z);

    public static Line[] Lines(float x, float y, float z, float? nextX, float? nextY, float yaw)
    {
        z += 12;
        if (nextX == null || nextY == null)
            return new[]
            {
                new Line(x - 12, y - 12, x + 12, y + 12, z),
                new Line(x - 12, y + 12, x + 12, y - 12, z),
            };
        float dx = nextX.Value - x,
            dy = nextY.Value - y,
            length = MathF.Sqrt(dx * dx + dy * dy);
        if (length < .01f)
        {
            float angle = (float.IsFinite(yaw) ? yaw : 0) * MathF.PI / 180;
            dx = MathF.Cos(angle);
            dy = MathF.Sin(angle);
        }
        else
        {
            dx /= length;
            dy /= length;
        }
        float tipX = x + 18 * dx,
            tipY = y + 18 * dy,
            backX = x - 18 * dx,
            backY = y - 18 * dy;
        return new[]
        {
            new Line(backX - 14 * dy, backY + 14 * dx, tipX, tipY, z),
            new Line(backX + 14 * dy, backY - 14 * dx, tipX, tipY, z),
        };
    }
}
