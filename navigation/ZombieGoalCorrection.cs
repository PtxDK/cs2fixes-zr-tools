using CounterStrikeSharp.API.Core;
using CounterStrikeSharp.API.Modules.Utils;

namespace BotNav;

public partial class BotNavPlugin
{
    private void CorrectZombieGoal(AutomaticRoute route, CCSPlayerPawn pawn, float now, bool pursuing)
    {
        if (
            cornerInputs.ContainsKey(pawn.Handle)
            || crouchInputs.TryGetValue(pawn.Handle, out var crawl) && crawl.Goal != null
            || breakableInputs.ContainsKey(pawn.Handle)
            || route.LadderActive
            || jumpSequences.ContainsKey(pawn.Handle)
            || swimmingInputs.ContainsKey(pawn.Handle)
            || !Config.EnforceZombieForwardGoals
            || pawn.Bot == null
            || pawn.AbsOrigin == null
            || now - route.LastIssue < Config.GoalCorrectionIntervalSeconds
        )
            return;
        var o = pawn.AbsOrigin;
        if (!pursuing && route.Finished)
            return;
        Vector target;
        if (pursuing && route.HasEnemyPosition)
            target = new Vector(route.EnemyX, route.EnemyY, route.EnemyZ);
        else if (!pursuing)
            target = route.Points[route.Cursor.TargetIndex];
        else
            return;
        float dx = target.X - o.X,
            dy = target.Y - o.Y;
        double distance = Math.Sqrt(dx * dx + dy * dy);
        // Leave native knife attacks and close-range combat movement alone.
        if (pursuing && distance <= Config.PursuitMeleeDistance)
            return;
        bool hasPath = TryReadPathSnapshot(pawn.Bot, out var path, out _) && path.Nodes.Length > 0;
        double error = 0;
        if (hasPath)
        {
            var end = path.Nodes[^1].Position;
            error = Math.Sqrt(Math.Pow(end.X - target.X, 2) + Math.Pow(end.Y - target.Y, 2));
        }
        bool movingAway =
            distance > 0 && (pawn.AbsVelocity.X * dx + pawn.AbsVelocity.Y * dy) / distance < -40;
        bool wrongGoal = hasPath && error > (pursuing ? 192 : 32);
        if (!hasPath || wrongGoal)
        {
            InvokeMoveTo(pawn.Bot, target.X, target.Y, target.Z, RouteType.Fastest);
            route.LastIssue = now;
            Console.WriteLine(
                $"[ZRNavigation] AUTO CORRECT bot={route.Bot.PlayerName}; mode={(pursuing ? "chase" : "route")}; point={route.Stage + 1}; no_path={!hasPath}; wrong_goal={wrongGoal}; moving_away={movingAway}; damage_recent={now - route.LastDamage < 2}; position={o}; target={target}"
            );
        }
    }
}
