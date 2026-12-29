using CounterStrikeSharp.API.Core;
using CounterStrikeSharp.API.Modules.Utils;
using Nvm.Routes;

namespace BotNav;

public partial class BotNavPlugin
{
    private sealed record GapPlan(int Exit, Queue<Vector> Steps, float Expires);

    // Check geometry on the route timer. Cache the turns so we keep steering
    // through the gap even when the remaining boards come back into view.
    private bool FollowOpenPassage(AutomaticRoute route, CCSPlayerPawn pawn, Vector origin, float now)
    {
        if (route.Passage == null)
        {
            if (
                route.NextGapSearch > now
                || route.Pursuing
                || route.LadderActive
                || route.Finished
                || (pawn.Flags & 33) != 1
                || pawn.WaterLevel > .4f
                || jumpSequences.ContainsKey(pawn.Handle)
            )
                return false;

            int exit = route.Cursor.TargetIndex;
            Vector face;
            bool marked = attackPointRuns.TryGetValue(pawn.Handle, out var run);
            if (run != null)
            {
                if (!ReferenceEquals(run.Route, route) || run.WaitingGate || run.DoorState != "none")
                    return false;
                exit = RouteAttack.PassageExit(route.Graph, run.Node);
                if (exit < 0)
                    return false;
                var hit = route.Traversal[run.Node].Attack!;
                face = new Vector(hit.X, hit.Y, hit.Z);
            }
            else if (
                breakableInputs.TryGetValue(pawn.Handle, out var attack)
                && !attack.HoldPosition
                && attack.Name == "func_breakable"
                && route.Traversal[exit].Movement == "walk"
            )
                face = attack.Hit;
            else
                return false;

            route.NextGapSearch = now + 1;
            var plan = FindPassage(route, pawn, origin, face, exit, now);
            if (plan == null || !route.Cursor.RecoverAt(plan.Exit))
                return false;
            if (marked)
                route.Cursor.SealAttackPassage();
            attackPointRuns.Remove(pawn.Handle);
            RemoveBreakable(pawn);
            route.LastIssue = -100;
            route.Passage = plan;
            Console.WriteLine(
                $"[ZRNavigation] OPEN PASSAGE bot={route.Bot.PlayerName}; marked={marked}; exit={plan.Exit + 1}; steps={plan.Steps.Count}; position={origin}"
            );
        }
        var path = route.Passage;
        while (
            path.Steps.TryPeek(out var step)
            && Math.Pow(step.X - origin.X, 2) + Math.Pow(step.Y - origin.Y, 2) <= 12 * 12
        )
            path.Steps.Dequeue();
        if (
            now >= path.Expires
            || route.Cursor.TargetIndex != path.Exit
            || !path.Steps.TryPeek(out var next)
            || !ClearLandingPath(pawn, origin, next, maxDrop: 42)
        )
        {
            route.Passage = null;
            cornerInputs.Remove(pawn.Handle);
            return false;
        }
        cornerInputs[pawn.Handle] = new(route.Bot, next, now, 6, true);
        return true;
    }

    private GapPlan? FindPassage(
        AutomaticRoute route,
        CCSPlayerPawn pawn,
        Vector origin,
        Vector face,
        int exit,
        float now
    )
    {
        var goal = route.Points[exit];
        float dx = goal.X - origin.X,
            dy = goal.Y - origin.Y;
        float length = MathF.Sqrt(dx * dx + dy * dy);
        if (length is < 16 or > 420 || Math.Abs(goal.Z - origin.Z) > 44 || !route.Cursor.CanRejoin(exit))
            return null;
        bool Clear(Vector from, Vector to) => ClearLandingPath(pawn, from, to, maxDrop: 42);
        if (Clear(origin, goal))
            return new(exit, new Queue<Vector>(new[] { goal }), now + 3);

        // Align before the panel, cross straight, then turn toward the route.
        // Screen closed lanes with one body sweep before checking footing.
        dx /= length;
        dy /= length;
        float depth = (face.X - origin.X) * dx + (face.Y - origin.Y) * dy;
        if (depth < 0 || depth > length || depth > 210)
            return null;
        foreach (float side in AttackSpacing.GapOffsets())
        {
            Vector At(float along) =>
                new(origin.X + dx * along - dy * side, origin.Y + dy * along + dx * side, origin.Z);
            var near = At(Math.Max(0, depth - 40));
            var far = At(Math.Min(length, depth + 56));
            var span = Trace.TraceHullShape(
                new Vector(near.X, near.Y, origin.Z + 18),
                new Vector(far.X, far.Y, origin.Z + 18),
                new Vector(-16, -16, 0),
                new Vector(16, 16, 54),
                pawn,
                ladderGeometry
            );
            if (
                span.IsAllSolid
                || span.DidHit()
                || !SupportedFoot(pawn, near.X, near.Y, origin.Z, 42, out float first)
                || !SupportedFoot(pawn, far.X, far.Y, first, 42, out float last)
            )
                continue;
            near.Z = first;
            far.Z = last;
            if (Clear(origin, near) && Clear(near, far) && Clear(far, goal))
                return new(exit, new Queue<Vector>(new[] { near, far, goal }), now + 4);
        }
        return null;
    }
}
