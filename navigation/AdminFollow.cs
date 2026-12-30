using CounterStrikeSharp.API.Core;
using CounterStrikeSharp.API.Modules.Utils;
using Vector3 = System.Numerics.Vector3;

namespace BotNav;

public partial class BotNavPlugin
{
    private readonly Dictionary<uint, FollowTrail> followTrails = new();

    private void FollowAdmin(
        CCSPlayerController bot,
        CCSPlayerPawn pawn,
        CCSPlayerPawn player,
        Vector goal,
        float now
    )
    {
        uint key = bot.PlayerPawn.Raw;
        uint leader = followers[key];
        if (!followTrails.TryGetValue(key, out var trail) || trail.Leader != leader)
            followTrails[key] = trail = new(leader, bot.PlayerName);

        var origin = pawn.AbsOrigin!;
        var start = new Vector3(origin.X, origin.Y, origin.Z);
        var target = new Vector3(goal.X, goal.Y, goal.Z);
        trail.Distance = new System.Numerics.Vector2(goal.X - origin.X, goal.Y - origin.Y).Length();
        trail.Height = goal.Z - origin.Z;
        trail.Observe(target, (player.Flags & 1) != 0);

        // A visible leader can be many steps above the bot. Check the next
        // stride for support rather than requiring both feet on the same level.
        bool CanWalk(Vector point)
        {
            if ((pawn.Flags & 1) == 0)
                return false;
            var sight = Trace.TraceEndShape(
                new Vector(origin.X, origin.Y, origin.Z + 36),
                new Vector(point.X, point.Y, point.Z + 36),
                pawn,
                ladderGeometry
            );
            return !sight.IsAllSolid && !sight.DidHit() && ClearLandingPath(pawn, origin, point, ramp: true);
        }

        bool close = FollowTrail.Close(trail.Distance, trail.Height);
        if (CanWalk(goal))
        {
            trail.Mode = close ? "hold" : "direct";
            trail.NextPath = now;
            cornerInputs[pawn.Handle] = new(
                bot,
                new Vector(goal.X, goal.Y, goal.Z),
                now,
                FollowTrail.StopRadius(trail.Height),
                DirectWalk: true
            );
            trail.SkipPassed(start, target);
            return;
        }

        var step = trail.Next(start);
        var next = step is { } p ? new Vector(p.X, p.Y, p.Z) : goal;
        if (step != null && Vector3.DistanceSquared(step.Value, target) > 16 * 16 && CanWalk(next))
        {
            trail.Mode = "trail";
            trail.NextPath = now;
            cornerInputs[pawn.Handle] = new(bot, next, now, 16, DirectWalk: true);
            return;
        }

        // Give native navigation time to use the path it computed.
        cornerInputs.Remove(pawn.Handle);
        trail.Mode = "native";
        if (now >= trail.NextPath)
        {
            InvokeMoveTo(pawn.Bot!, next.X, next.Y, next.Z, RouteType.Fastest);
            trail.NextPath = now + 1;
        }
    }
}
