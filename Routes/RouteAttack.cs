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
    // Avoid reserving an angled stance on the neighboring panel of a double door.
    public static bool OwnSide(float x, float y, float tx, float ty, float otherX, float otherY)
    {
        float dx = otherX - tx,
            dy = otherY - ty,
            d2 = dx * dx + dy * dy;
        return d2 < 32 * 32 || d2 > 96 * 96 || 2 * ((x - tx) * dx + (y - ty) * dy) <= d2;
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
        bool waitForInteraction = false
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
    public static bool AdjacentPanels(GraphPoint a, GraphPoint b) =>
        a.Movement == "attack"
        && b.Movement == "attack"
        && a.Attack is { EntityClass: "func_breakable", EntityName.Length: > 0 } left
        && b.Attack is { EntityClass: "func_breakable", EntityName.Length: > 0 } right
        && left.EntityName != right.EntityName
        && Math.Abs(left.Z - right.Z) < 48
        && Math.Pow(left.X - right.X, 2) + Math.Pow(left.Y - right.Y, 2) is >= 38 * 38 and <= 96 * 96
        && (left.X - a.X) * (right.X - b.X) + (left.Y - a.Y) * (right.Y - b.Y) > 0;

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
