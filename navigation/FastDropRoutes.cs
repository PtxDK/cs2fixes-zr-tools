using CounterStrikeSharp.API;
using CounterStrikeSharp.API.Core;
using CounterStrikeSharp.API.Modules.Utils;
using Nvm.Routes;

namespace BotNav;

public partial class BotNavPlugin
{
    private bool UpdateFastDrop(AutomaticRoute route, CCSPlayerPawn pawn, float now)
    {
        var origin = pawn.AbsOrigin!;
        int index = route.Cursor.TargetIndex;
        if (route.DropColumn == null)
        {
            if (
                !route.Graph.DescendingLadders[index]
                || pawn.MoveType != MoveType_t.MOVETYPE_WALK
                || now - route.LastDropProbe < .5f
            )
                return false;
            route.LastDropProbe = now;
            var rung = route.Points[index];
            if (Math.Pow(rung.X - origin.X, 2) + Math.Pow(rung.Y - origin.Y, 2) > 128 * 128)
                return false;
            int lower = route
                .Graph.Next[index]
                .FirstOrDefault(
                    i =>
                        route.Traversal[i].Movement == "walk"
                        && TraversalRecovery.DropHeight(origin.Z - route.Points[i].Z),
                    -1
                );
            if (lower < 0)
                return false;
            float floorZ = route.Points[lower].Z,
                yaw = (route.Traversal[index].LadderYaw ?? route.LadderYaw) * MathF.PI / 180;
            var offsets = new[] { (0f, 0f), (16f, 0f), (16f, -16f), (16f, 16f), (32f, -16f), (32f, 16f) };
            foreach (var (ahead, side) in offsets)
            {
                float x = rung.X + MathF.Cos(yaw) * ahead - MathF.Sin(yaw) * side,
                    y = rung.Y + MathF.Sin(yaw) * ahead + MathF.Cos(yaw) * side;
                var support = Trace.TraceHullShape(
                    new Vector(x, y, origin.Z + 4),
                    new Vector(x, y, floorZ - 24),
                    new Vector(-4, -4, 0),
                    new Vector(4, 4, 2),
                    pawn,
                    ladderGeometry
                );
                if (
                    !support.DidHit()
                    || support.IsAllSolid
                    || support.Normal.Z < .65f
                    || Math.Abs(support.EndPos.Z - floorZ) > 24
                    || !TraversalRecovery.DropHeight(origin.Z - support.EndPos.Z)
                )
                    continue;
                var top = new Vector(x, y, origin.Z + 4);
                var bottom = new Vector(x, y, support.EndPos.Z + 4);
                var shaft = Trace.TraceHullShape(
                    top,
                    bottom,
                    new Vector(-16, -16, 0),
                    new Vector(16, 16, 72),
                    pawn,
                    ladderGeometry
                );
                var approach = Trace.TraceHullShape(
                    new Vector(origin.X, origin.Y, origin.Z + 4),
                    top,
                    new Vector(-16, -16, 0),
                    new Vector(16, 16, 72),
                    pawn,
                    ladderGeometry
                );
                if (shaft.DidHit() || shaft.IsAllSolid || approach.DidHit() || approach.IsAllSolid)
                    continue;
                route.DropColumn = new Vector(x, y, support.EndPos.Z);
                route.DropFloorZ = support.EndPos.Z;
                route.DropStarted = now;
                route.LadderActive = true;
                route.LadderExiting = false;
                Console.WriteLine(
                    $"[ZRNavigation] DROP BEGIN bot={route.Bot.PlayerName}; point={index + 1}; column={route.DropColumn}; height={origin.Z - support.EndPos.Z:F1}; no_teleport=True"
                );
                break;
            }
        }
        if (route.DropColumn is not { } column)
            return false;
        bool grounded = (pawn.Flags & 1) != 0;
        if (grounded && Math.Abs(origin.Z - route.DropFloorZ) <= 18)
        {
            route.DropColumn = null;
            route.LadderActive = false;
            route.LastIssue = -100;
            route.LastProgress = now;
            Console.WriteLine($"[ZRNavigation] DROP LANDED bot={route.Bot.PlayerName}; position={origin}");
            return false;
        }
        if (
            now - route.DropStarted > 5
            || pawn.MoveType == MoveType_t.MOVETYPE_LADDER && origin.Z > route.DropFloorZ + 24
        )
        {
            route.DropColumn = null;
            route.LadderActive = false;
            route.LastIssue = -100;
            Console.WriteLine($"[ZRNavigation] DROP FALLBACK bot={route.Bot.PlayerName}; position={origin}");
            return false;
        }
        var bot = pawn.Bot!;
        var move = pawn.MovementServices!;
        Vector goal = column;
        if (pawn.MoveType == MoveType_t.MOVETYPE_LADDER && route.Traversal[index].Movement == "walk")
            goal = route.Points[index];
        float dx = goal.X - origin.X,
            dy = goal.Y - origin.Y,
            distance = MathF.Sqrt(dx * dx + dy * dy),
            look = MathF.Atan2(dy, dx) * 180 / MathF.PI;
        bot.IsRunning = true;
        bot.LookYaw = look;
        bot.LookPitch = 0;
        bot.InhibitLookAroundTimestamp = now + 1;
        pawn.EyeAngles.Y = pawn.V_angle.Y = look;
        pawn.EyeAngles.X = pawn.V_angle.X = 0;
        float speed = distance > 6 ? MathF.Min(140, distance * 6) : 0;
        bot.ForwardSpeed = speed;
        bot.LeftSpeed = 0;
        move.CmdForwardMove = speed > 0 ? 1 : 0;
        move.CmdLeftMove = 0;
        bot.ButtonFlags = (bot.ButtonFlags & ~(MoveMask | JumpMask)) | (speed > 0 ? 8UL : 0);
        move.QueuedButtonDownMask =
            (move.QueuedButtonDownMask & ~(MoveMask | JumpMask)) | (speed > 0 ? 8UL : 0);
        move.QueuedButtonChangeMask |= MoveMask | JumpMask;
        return true;
    }
}
