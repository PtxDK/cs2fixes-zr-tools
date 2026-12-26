using CounterStrikeSharp.API;
using CounterStrikeSharp.API.Core;
using CounterStrikeSharp.API.Modules.Utils;
using Nvm.Routes;

namespace BotNav;

public partial class BotNavPlugin
{
    private bool RejoinGroundRoute(AutomaticRoute route, CCSPlayerPawn pawn, float now, string reason)
    {
        if (
            pawn.Bot == null
            || pawn.AbsOrigin == null
            || pawn.MoveType != MoveType_t.MOVETYPE_WALK
            || (pawn.Flags & 33) != 1
            || route.Pursuing
            || now < route.GroundRejoinAfter
        )
            return false;
        var origin = pawn.AbsOrigin;
        int nearest = GroundRouteRejoin.Select(
            route.Graph,
            origin.X,
            origin.Y,
            origin.Z,
            route.Cursor.CanRejoin
        );
        if (nearest < 0 || nearest == route.Cursor.TargetIndex)
            return false;
        int previous = route.Cursor.TargetIndex;
        route.ResetLadder();
        if (!route.Cursor.RecoverAt(nearest))
            return false;
        route.LastIssue = -100;
        route.LastProgress = now;
        route.GroundBest = float.PositiveInfinity;
        route.GroundProgress = now;
        route.Cursor.AcceptLadderLanding(origin.X, origin.Y, origin.Z);
        route.GroundTarget = route.Cursor.TargetIndex;
        route.GroundRejoinAfter = now + 10;
        var target = route.Points[route.Cursor.TargetIndex];
        InvokeMoveTo(pawn.Bot, target.X, target.Y, target.Z, RouteType.Fastest);
        Console.WriteLine(
            $"[ZRNavigation] GROUND REJOIN bot={route.Bot.PlayerName}; previous={previous + 1}; nearest={nearest + 1}; reason={reason}; position={origin}"
        );
        return true;
    }

    private void CheckGroundRouteRecovery(AutomaticRoute route, CCSPlayerPawn pawn, float now)
    {
        if (pawn.AbsOrigin == null || route.Finished)
            return;
        var origin = pawn.AbsOrigin;
        var target = route.Points[route.Cursor.TargetIndex];
        float distance = (float)
            Math.Sqrt(
                Math.Pow(target.X - origin.X, 2)
                    + Math.Pow(target.Y - origin.Y, 2)
                    + 4 * Math.Pow(target.Z - origin.Z, 2)
            );
        if (route.GroundTarget != route.Cursor.TargetIndex)
        {
            route.GroundTarget = route.Cursor.TargetIndex;
            route.GroundBest = distance;
            route.GroundProgress = now;
        }
        if (
            route.Pursuing
            || route.LadderActive
            || pawn.MoveType != MoveType_t.MOVETYPE_WALK
            || (pawn.Flags & 33) != 1
        )
        {
            route.GroundBest = distance;
            route.GroundProgress = now;
            return;
        }
        if (distance < route.GroundBest - 24)
        {
            route.GroundBest = distance;
            route.GroundProgress = now;
        }
        if (
            now >= route.NextLevelProbe
            && now >= route.GroundRejoinAfter
            && !route.LadderExiting
            && !route.WaitingAtPoint
            && route.DropColumn == null
            && !route.Cursor.RouteLocked
            && route.Cursor.TrialFork < 0
            && pawn.WaterLevel < .4f
            && GroundRouteRejoin.HighWalk(
                route.Traversal[route.Cursor.TargetIndex].Movement,
                target.Z - origin.Z,
                now - route.GroundProgress
            )
        )
        {
            route.NextLevelProbe = now + 2;
            foreach (
                int node in GroundRouteRejoin.NearbyWalks(
                    route.Graph,
                    route.Cursor,
                    origin.X,
                    origin.Y,
                    origin.Z
                )
            )
            {
                int previous = route.Cursor.TargetIndex;
                if (!ClearLandingPath(pawn, origin, route.Points[node]) || !route.Cursor.RecoverAt(node))
                    continue;
                route.LastIssue = -100;
                route.GroundRejoinAfter = now + 10;
                route.GroundTarget = -1;
                route.LastProgress = now;

                Console.WriteLine(
                    $"[ZRNavigation] LEVEL REJOIN bot={route.Bot.PlayerName}; old={previous + 1}; next={node + 1}"
                );
                return;
            }
        }
        if (now - route.GroundProgress >= 10)
            RejoinGroundRoute(route, pawn, now, "no-approach-progress");
    }
}
