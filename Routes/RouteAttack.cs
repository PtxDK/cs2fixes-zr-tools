using Nvm.ZRTools;

namespace Nvm.Routes;

public enum AttackPhase
{
    Approach,
    Attack,
    Probe,
    Return,
    WaitInteraction,
    Complete,
}

// Decisions are sampled by the existing route timer, never a new per-tick trace.
public static class AttackSpacing
{
    // A bot already standing in the lane should claim it before a bot at the back.
    // Equal distances keep the existing update order so both cannot defer.
    public static bool YieldSlot(float distanceSquared, float otherDistanceSquared) =>
        otherDistanceSquared < 32 * 32 && otherDistanceSquared < distanceSquared;

    // A trace extends beyond the saved face. A lintel in that extra distance
    // is not evidence that the panel is still there.
    public static bool WorldBehindPanel(string? hit, float distance, float faceDistance) =>
        hit is "worldent" or "worldspawn" && distance > faceDistance;

    // Avoid reserving an angled stance on the neighboring panel of a double door.
    public static bool OwnSide(float x, float y, float tx, float ty, float otherX, float otherY)
    {
        float dx = otherX - tx,
            dy = otherY - ty,
            d2 = dx * dx + dy * dy;
        return d2 < 32 * 32 || d2 > 96 * 96 || 2 * ((x - tx) * dx + (y - ty) * dy) <= d2;
    }

    public static readonly (float Side, float Height)[] BoardSamples =
    [
        (0, 44),
        (0, 14),
        (0, 68),
        (-16, 40),
        (16, 40),
        (-16, 8),
        (16, 8),
        (-16, 68),
        (16, 68),
    ];

    public static IEnumerable<float> GapOffsets()
    {
        for (int step = 16; step <= 128; step += 16)
        {
            yield return step;
            yield return -step;
        }
    }

    // All offsets are relative to the attacker. Ignore allies behind or beyond the panel.
    public static bool Blocks(float dx, float dy, float x, float y, float z)
    {
        float length2 = dx * dx + dy * dy,
            dot = x * dx + y * dy,
            cross = x * dy - y * dx;
        return Math.Abs(z) < 56 && dot > 0 && dot < length2 && cross * cross < 24 * 24 * length2;
    }
}

public sealed class AttackCycle
{
    public AttackPhase Phase { get; private set; } = AttackPhase.Approach;
    public int Swings { get; private set; }
    private int lastPrimary;
    private float phaseSince,
        lastUpdate,
        attackSeconds;
    private bool useIssued;

    public bool TryUse()
    {
        if (Phase is not (AttackPhase.Attack or AttackPhase.WaitInteraction) || useIssued)
            return false;
        useIssued = true;
        return true;
    }

    public void Update(
        float now,
        bool atSlot,
        bool clearShot,
        int primaryTick,
        bool passed,
        bool gone,
        bool waitForInteraction = false,
        bool productiveLane = false
    )
    {
        float dt = Math.Clamp(now - lastUpdate, 0, .5f);
        lastUpdate = now;
        if (gone)
        {
            Phase = AttackPhase.Complete;
            return;
        }
        if (Phase == AttackPhase.WaitInteraction)
        {
            if (!waitForInteraction)
            {
                Phase = AttackPhase.Probe;
                phaseSince = now;
            }
            return;
        }
        if (waitForInteraction && Phase == AttackPhase.Probe)
        {
            Phase = AttackPhase.WaitInteraction;
            return;
        }
        if (Phase is AttackPhase.Approach or AttackPhase.Return)
        {
            if (atSlot && clearShot)
            {
                Phase = AttackPhase.Attack;
                useIssued = false;
                Swings = 0;
                attackSeconds = 0;
                lastPrimary = primaryTick;
                phaseSince = now;
            }
            return;
        }
        if (Phase == AttackPhase.Attack)
        {
            if (clearShot)
                attackSeconds += dt;
            if (clearShot && primaryTick > lastPrimary && lastPrimary > 0)
                Swings++;
            lastPrimary = primaryTick;
            if (Swings >= 10 && productiveLane && !waitForInteraction)
            {
                Swings = 0;
                attackSeconds = 0;
                useIssued = false;
                return;
            }
            if (Swings >= 10 || attackSeconds >= 12)
            {
                Phase = waitForInteraction ? AttackPhase.WaitInteraction : AttackPhase.Probe;
                phaseSince = now;
            }
        }
        else if (Phase == AttackPhase.Probe)
        {
            if (passed)
                Phase = AttackPhase.Complete;
            else if (now - phaseSince >= 3)
            {
                Phase = AttackPhase.Return;
                phaseSince = now;
            }
        }
    }
}

public static class RouteAttack
{
    // A row is defined by the direction and spacing of contacts. Many maps
    // use one unnamed breakable for the whole width of a gate.
    public static bool AdjacentPanels(GraphPoint a, GraphPoint b)
    {
        if (
            a.Movement != "attack"
            || b.Movement != "attack"
            || a.Attack is not { EntityClass: "func_breakable" } left
            || b.Attack is not { EntityClass: "func_breakable" } right
            || Math.Abs(left.Z - right.Z) >= 48
            || Math.Abs(a.Z - b.Z) > 18
        )
            return false;
        float dx = right.X - left.X,
            dy = right.Y - left.Y;
        float ax = left.X - a.X,
            ay = left.Y - a.Y,
            bx = right.X - b.X,
            by = right.Y - b.Y;
        // Reject successive obstacles in depth, including opposite sides of a wall.
        bool Lateral(float x, float y) => MathF.Abs(x * dx + y * dy) <= 28 * MathF.Sqrt(x * x + y * y);
        return dx * dx + dy * dy is >= 38 * 38 and <= 96 * 96
            && ax * bx + ay * by > 0
            && Lateral(ax, ay)
            && Lateral(bx, by);
    }

    public static IEnumerable<(int Node, int Slot)> FrontRow(RouteGraph graph, int node)
    {
        // Fill every straight lane before sharing panels. Bound the work to
        // the two closest linked markers on either side.
        var row = new List<int>(5) { node };
        foreach (bool forward in new[] { true, false })
        {
            var links = forward ? graph.Next : graph.Previous;
            var reverse = forward ? graph.Previous : graph.Next;
            int at = node;
            for (int count = 0; count < 2; count++)
            {
                if (
                    links[at] is not [var neighbor]
                    || reverse[neighbor].Length != 1
                    || neighbor == node
                    || !AdjacentPanels(graph.Points[at], graph.Points[neighbor])
                )
                    break;
                row.Add(neighbor);
                at = neighbor;
            }
        }
        for (int slot = 0; slot < 3; slot++)
            foreach (int station in row)
                yield return (station, slot);
    }

    public static int RowCenter(RouteGraph graph, int node)
    {
        if (graph.AttackGroups[node].Length < 2)
            return node;
        var row = FrontRow(graph, node).TakeWhile(p => p.Slot == 0).Select(p => p.Node).ToArray();
        // Graph indices change during editing. Pick a physical center.
        float x = row.Average(i => graph.Points[i].X),
            y = row.Average(i => graph.Points[i].Y);
        return row.OrderBy(i => Math.Pow(graph.Points[i].X - x, 2) + Math.Pow(graph.Points[i].Y - y, 2))
            .ThenBy(i => i)
            .First();
    }

    // A standalone side panel operates a gate elsewhere. The wall or door
    // exposed behind it is not the next thing the route asks us to attack.
    public static bool SidePanel(RouteGraph graph, int node) =>
        graph.Points[node].Attack?.EntityClass == "func_breakable"
        && graph.AttackGroups[node].Length == 1
        && graph.Next[node] is [var next]
        && graph.Points[next].Movement == "walk"
        && PassageExit(graph, node) < 0;

    // Only cross an unbranched row of breakables into an ordinary walk.
    public static int PassageExit(RouteGraph graph, int node)
    {
        var entry = graph.Points[node];
        for (int count = 0; count < 6; count++)
        {
            if (
                graph.Points[node].Attack?.EntityClass != "func_breakable"
                || graph.Next[node] is not [var next]
            )
                return -1;
            var exit = graph.Points[next];
            if (exit.Movement == "walk")
            {
                // A clear walk beside a switch panel says nothing about whether it broke.
                return CrossedFace(exit.X, exit.Y, entry.X, entry.Y, entry.Attack!) ? next : -1;
            }
            if (graph.Previous[next].Length != 1 || !AdjacentPanels(graph.Points[node], graph.Points[next]))
                return -1;
            node = next;
        }
        return -1;
    }

    public static bool ReturnAnchorLost(
        float x,
        float y,
        float z,
        float anchorX,
        float anchorY,
        float anchorZ
    ) => Math.Pow(x - anchorX, 2) + Math.Pow(y - anchorY, 2) > 768 * 768 || Math.Abs(z - anchorZ) > 256;

    public static bool AllowObstacleRecovery(AttackPhase phase) => phase == AttackPhase.Probe;

    public static bool AutoDetectSurface(string name, bool damageable, float normalZ) =>
        float.IsFinite(normalZ) && Math.Abs(normalZ) < .5f && AutoDetect(name, damageable);

    public static bool Button(string name) =>
        name is "func_button" or "func_physical_button" or "func_rot_button" or "momentary_rot_button";

    public static bool RaisedBreakable(string name, float standZ, float hitZ) =>
        name.StartsWith("func_breakable", StringComparison.Ordinal)
        && hitZ > standZ + 104
        && hitZ - standZ <= FloorSearchDepth;

    public const float FloorSearchDepth = 512;

    public static bool KnifeHeight(float standZ, float hitZ) => MathF.Abs(standZ + 64 - hitZ) <= 40;

    public static bool AutoDetect(string name, bool damageable) =>
        name.StartsWith("func_breakable", StringComparison.Ordinal)
        || name.StartsWith("func_physbox", StringComparison.Ordinal)
        || name.StartsWith("func_door", StringComparison.Ordinal)
        || Button(name)
        || name is "prop_door_rotating" or "func_shatterglass" or "dz_door"
        || damageable
            && (
                name.StartsWith("prop_physics", StringComparison.Ordinal)
                || name.StartsWith("prop_dynamic", StringComparison.Ordinal)
            );

    public static (float X, float Y) Slot(float x, float y, float anchorX, float anchorY, int slot)
    {
        float yaw = MathF.Atan2(anchorY - y, anchorX - x);
        float[] angles = { 0, -55, 55 };
        yaw += angles[Math.Clamp(slot, 0, 2)] * MathF.PI / 180;
        return (x + 44 * MathF.Cos(yaw), y + 44 * MathF.Sin(yaw));
    }

    // A flat front keeps players out of each other's swings. Offset only
    // enough to clear the next player while staying within knife reach.
    public static (float X, float Y) PanelSlot(GraphPoint panel, int slot)
    {
        var hit = panel.Attack!;
        float dx = panel.X - hit.X,
            dy = panel.Y - hit.Y;
        float length = MathF.Max(1, MathF.Sqrt(dx * dx + dy * dy));
        float lateral = slot switch
        {
            1 => -38,
            2 => 38,
            _ => 0,
        };
        return (hit.X + (dx * 34 - dy * lateral) / length, hit.Y + (dy * 34 + dx * lateral) / length);
    }

    public static bool CrossedFace(float x, float y, float standX, float standY, AttackTarget target)
    {
        if (Button(target.EntityClass))
            return true;
        float dx = target.X - standX,
            dy = target.Y - standY,
            len = MathF.Sqrt(dx * dx + dy * dy);
        return len > 1 && ((x - target.X) * dx + (y - target.Y) * dy) / len >= 8;
    }

    public static bool Passed(
        float x,
        float y,
        float z,
        float fromX,
        float fromY,
        float fromZ,
        float nextX,
        float nextY,
        float nextZ
    )
    {
        float dx = nextX - fromX,
            dy = nextY - fromY,
            len = MathF.Sqrt(dx * dx + dy * dy);
        return len > 8
            && ((x - fromX) * dx + (y - fromY) * dy) / len >= MathF.Min(96, len * .75f)
            && MathF.Abs(z - nextZ) <= 96;
    }

    public static RouteLadderMarker.Line[] Marker(float x, float y, float z, float yaw, AttackTarget target)
    {
        float sx = -MathF.Sin(yaw * MathF.PI / 180),
            sy = MathF.Cos(yaw * MathF.PI / 180);
        var list = new List<RouteLadderMarker.Line>();
        void Blade(float direction)
        {
            list.Add(
                new(
                    x - sx * 12 * direction,
                    y - sy * 12 * direction,
                    z + 8,
                    x + sx * 12 * direction,
                    y + sy * 12 * direction,
                    z + 36
                )
            );
            list.Add(
                new(
                    x - sx * 14 * direction,
                    y - sy * 14 * direction,
                    z + 16,
                    x - sx * 2 * direction,
                    y - sy * 2 * direction,
                    z + 16
                )
            );
        }
        Blade(1);
        Blade(-1);
        list.Add(new(x, y, z + 22, target.X, target.Y, target.Z));
        list.Add(new(target.X - 8, target.Y, target.Z - 8, target.X + 8, target.Y, target.Z + 8));
        list.Add(new(target.X - 8, target.Y, target.Z + 8, target.X + 8, target.Y, target.Z - 8));
        return list.ToArray();
    }
}
