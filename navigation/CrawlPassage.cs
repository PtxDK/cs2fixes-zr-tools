using CounterStrikeSharp.API;
using CounterStrikeSharp.API.Core;
using CounterStrikeSharp.API.Modules.Utils;
using Nvm.Routes;

namespace BotNav;

public partial class BotNavPlugin
{
    // Find a crouched lane across the face of a wall. A half-width
    // probe locates the opening, then two side traces give its centre.
    private CrouchInput? CrawlOpening(
        AutomaticRoute route,
        CCSPlayerPawn pawn,
        Vector origin,
        Vector goal,
        float now
    )
    {
        if (Math.Abs(goal.Z - origin.Z) > 18)
            return null;
        var mins = new Vector(-15.9f, -15.9f, 4);
        var maxs = new Vector(15.9f, 15.9f, 53.9f);
        var wall = Trace.TraceHullShape(
            origin,
            new Vector(goal.X, goal.Y, origin.Z),
            mins,
            maxs,
            pawn,
            ladderGeometry
        );
        if (!wall.DidHit() || wall.IsAllSolid || Math.Abs(wall.Normal.Z) > .15f)
            return null;
        // Work in the wall's local frame. Look one player half-width
        // past the contact plane, then scan outwards from the intended line.
        float fx = -wall.Normal.X,
            fy = -wall.Normal.Y;
        float dx = goal.X - origin.X,
            dy = goal.Y - origin.Y;
        float front = dx * fx + dy * fy;
        if (front < 10 || front > 160)
            return null;
        float lateral = dy * fx - dx * fy;
        float depth = Math.Min(front + 8, front * wall.Fraction + 17);
        Vector At(float side, float ahead) =>
            new(origin.X - side * fy + fx * ahead, origin.Y + side * fx + fy * ahead, origin.Z);
        // At the edge of a crate the pawn can stand on its heels.
        // A centre-only floor probe would reject a small sideways shuffle.
        bool CanSlide(float shift)
        {
            var edge = At(shift, 0);
            if (Math.Abs(shift) > 24)
                return TryCrawlLeg(pawn, origin, edge, out _);
            var side = Trace.TraceHullShape(origin, edge, mins, maxs, pawn, ladderGeometry);
            return !side.DidHit() && !side.IsAllSolid;
        }
        var half = new Vector(-8, -8, 4);
        var top = new Vector(8, 8, 53.9f);
        ReadOnlySpan<float> offsets = [0, -12, 12, -24, 24, -36, 36, -48, 48];
        foreach (float offset in offsets)
        {
            float shift = lateral + offset;
            if (Math.Abs(shift) > 80)
                continue;
            var middle = At(shift, depth);
            var left = Trace.TraceHullShape(middle, At(shift - 32, depth), half, top, pawn, ladderGeometry);
            if (left.IsAllSolid)
                continue;
            var right = Trace.TraceHullShape(middle, At(shift + 32, depth), half, top, pawn, ladderGeometry);
            if (
                right.IsAllSolid || RouteCrouch.OpeningOffset(left.Fraction, right.Fraction) is not { } center
            )
                continue;
            shift += center;
            var edge = At(shift, 0);
            var exit = At(shift, depth);
            var passage = Trace.TraceHullShape(edge, exit, mins, maxs, pawn, ladderGeometry);
            if (
                passage.IsAllSolid
                || passage.DidHit()
                || !CanSlide(shift)
                || !SupportedFoot(pawn, exit.X, exit.Y, origin.Z, 18, out _)
            )
                continue;
            return new(route.Bot, exit, now, (fx, fy));
        }
        // A thin lip or beveled opening may have no continuous straight
        // corridor. Slide along the supported face towards the marker.
        if (Math.Abs(lateral) is > 1 and < 80 && CanSlide(lateral))
            return new(route.Bot, At(lateral, depth), now, (fx, fy));
        return null;
    }

    // When the far end fails clearance, keep driving over a short
    // supported stretch. The next route sample rechecks the entrance.
    private Vector? ShortCrawlGoal(CCSPlayerPawn pawn, Vector origin, Vector target)
    {
        float dx = target.X - origin.X,
            dy = target.Y - origin.Y;
        if (Math.Abs(target.Z - origin.Z) > 18 || RouteJump.Direction(dx, dy) is not { } forward)
            return null;
        float step = Math.Min(32, MathF.Sqrt(dx * dx + dy * dy));
        var ahead = new Vector(origin.X + forward.X * step, origin.Y + forward.Y * step, origin.Z);
        return
            SupportedFoot(pawn, ahead.X, ahead.Y, origin.Z, 18, out float floor)
            && Math.Abs(floor - origin.Z) <= 18
            ? ahead
            : null;
    }
}
