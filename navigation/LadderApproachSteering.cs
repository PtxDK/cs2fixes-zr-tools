using Nvm.Routes;

namespace BotNav;

public static class LadderApproachSteering
{
    // A clear mount corridor can start outside the 128-unit detachment radius.
    public static bool LeftApproach(bool attached, float horizontal, float elapsed) =>
        horizontal > 128 && (attached || horizontal > 320 || elapsed >= 2);

    // CS2 reports an outward surface normal. Climb into the face, not away from it.
    public static float ContactYaw(float saved, float nx, float ny)
    {
        float length = nx * nx + ny * ny;
        if (!float.IsFinite(length) || length < .5f || length > 1.1f)
            return saved;
        float into = MathF.Atan2(-ny, -nx) * 180 / MathF.PI;
        return Math.Abs(MathF.IEEERemainder(into - saved, 360)) > 35 ? into : saved;
    }

    // A wide ladder permits sideways drift. Correct it toward the recorded
    // rung, leaving a hull width for small offsets and fast diagonal climbs.
    public static float Centering(float dx, float dy, float faceX, float faceY)
    {
        float side = dy * faceX - dx * faceY;
        return Math.Abs(side) <= 32 ? 0 : Math.Clamp(side / 96, -.65f, .65f);
    }

    public static float? BaseHeight(RouteGraph graph, int target)
    {
        var queue = new Queue<int>();
        var seen = new HashSet<int> { target };
        queue.Enqueue(target);
        float? best = null;
        for (int depth = 0; queue.Count > 0 && depth < 32; depth++)
        {
            int count = queue.Count;
            while (count-- > 0)
            {
                int current = queue.Dequeue();
                for (int i = 0; i < graph.Points.Length; i++)
                {
                    if (!graph.Next[i].Contains(current) || !seen.Add(i))
                        continue;
                    var p = graph.Points[i];
                    if (p.Movement == "ladder")
                        queue.Enqueue(i);
                    else if (p.Z < graph.Points[target].Z - 16 && (!best.HasValue || p.Z > best))
                        best = p.Z;
                }
            }
            if (best.HasValue)
                return best;
        }
        return null;
    }

    public readonly record struct Input(float X, float Y, bool Aligning, float ForwardGap);

    public static Input Calculate(float dx, float dy, float faceYaw)
    {
        float angle = faceYaw * MathF.PI / 180,
            fx = MathF.Cos(angle),
            fy = MathF.Sin(angle),
            sx = -fy,
            sy = fx;
        float lateral = dx * sx + dy * sy,
            forward = dx * fx + dy * fy;
        if (MathF.Abs(lateral) <= 8)
            return new(fx, fy, false, forward);
        float side = MathF.Sign(lateral),
            push = forward > 24 ? .25f : 0,
            length = MathF.Sqrt(1 + push * push);
        return new((sx * side + fx * push) / length, (sy * side + fy * push) / length, true, forward);
    }
}
