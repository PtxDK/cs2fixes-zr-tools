namespace Nvm.Routes;

public static class RoutePointAim
{
    public static int Pick(
        PlacementPoint eye,
        PlacementPoint direction,
        IReadOnlyList<PlacementPoint> points,
        float maxDistance,
        float radius = 24
    )
    {
        if (!eye.Finite || !direction.Finite || !float.IsFinite(maxDistance) || maxDistance < 0)
            return -1;
        float len = MathF.Sqrt(
            direction.X * direction.X + direction.Y * direction.Y + direction.Z * direction.Z
        );
        if (len < .001f)
            return -1;
        float dx = direction.X / len,
            dy = direction.Y / len,
            dz = direction.Z / len;
        int best = -1;
        float miss = radius * radius,
            depth = float.PositiveInfinity;
        for (int i = 0; i < points.Count; i++)
        {
            var p = points[i];
            if (!p.Finite)
                continue;
            float x = p.X - eye.X,
                y = p.Y - eye.Y,
                z = p.Z - eye.Z,
                t = x * dx + y * dy + z * dz;
            if (t < 0 || t > maxDistance)
                continue;
            float d = MathF.Max(0, x * x + y * y + z * z - t * t);
            if (d < miss - .01f || Math.Abs(d - miss) <= .01f && t < depth)
            {
                best = i;
                miss = d;
                depth = t;
            }
        }
        return best;
    }
}
