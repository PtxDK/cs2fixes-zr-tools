using System.Numerics;

namespace BotNav;

// Keep copies of positions, never references to moving engine vectors.
internal sealed class FollowTrail(uint leader, string botName)
{
    public readonly uint Leader = leader;
    public readonly string BotName = botName;
    private readonly List<Vector3> steps = new();
    public int Count => steps.Count;
    public string Mode = "start";
    public float Distance;
    public float Height;
    public float NextPath;

    public void Observe(Vector3 goal, bool grounded)
    {
        if (steps.Count != 0)
        {
            float gap = Vector3.DistanceSquared(goal, steps[^1]);
            if (gap > 384 * 384)
                steps.Clear();
            else if (gap < 32 * 32)
                return;
        }
        if (!grounded)
            return;
        if (steps.Count == 24)
            steps.RemoveAt(0);
        steps.Add(goal);
    }

    // Consume crossed samples even if the bot cut a corner. A floor overhead
    // must not count as a reached sample.
    public Vector3? Next(Vector3 origin)
    {
        int reached = steps.FindLastIndex(p => Vector3.DistanceSquared(origin, p) <= 38 * 38);
        if (reached >= 0)
            steps.RemoveRange(0, reached + 1);
        return steps.Count == 0 ? null : steps[0];
    }

    public void SkipPassed(Vector3 origin, Vector3 target)
    {
        while (steps.Count != 0 && Vector3.Dot(steps[0] - origin, target - origin) <= 0)
            steps.RemoveAt(0);
    }

    public static float StopRadius(float height) => Math.Abs(height) <= 22 ? 56 : 12;

    public static bool Close(float distance, float height) =>
        distance <= StopRadius(height) && Math.Abs(height) <= 22;
}
