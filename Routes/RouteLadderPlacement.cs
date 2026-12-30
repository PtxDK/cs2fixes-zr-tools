using CounterStrikeSharp.API.Core;
using CounterStrikeSharp.API.Modules.Utils;

namespace Nvm.ZRTools;

public sealed partial class ZRTools
{
    private sealed record LadderPick(Vector Position, float Yaw);

    // The climb volume can be covered by a damageable brush. Resolve geometry first
    // for both appending and inserting, but always respect an explicit attack request.
    private (LadderPick? Ladder, AttackPlacement? Attack) PickRouteInteraction(
        RouteAimView view,
        bool ladder = false,
        bool attack = false,
        bool crouch = false
    )
    {
        if (attack)
            return (null, PickAttackPoint(view));
        if (crouch)
            return (null, null);
        if (ladder)
            return (PickLadderPoint(view), null);

        LadderPick? climb;
        try
        {
            climb = TryPickLadderPoint(view);
        }
        catch (InvalidOperationException)
        {
            // A pane can cover a ladder volume. Keep the ladder error unless
            // the visible face itself offers a valid attack position.
            var pane = TryPickAttackPoint(view);
            if (pane == null)
                throw;
            return (null, pane);
        }
        return climb != null ? (climb, null) : (null, TryPickAttackPoint(view));
    }

    private LadderPick? TryPickLadderPoint(RouteAimView view)
    {
        var hit = Trace.TraceShape(view.Eye, view.Angles, view.Pawn, placementCollision);
        string entity = TraceEntity(hit);
        bool ladderSurface =
            (hit.Contents & Contents.Ladder) != 0 || entity is "func_ladder" or "func_useableladder";
        if (
            !ladderSurface
            && hit.DidHit()
            && !hit.IsAllSolid
            && entity != "player"
            && MathF.Abs(hit.Normal.Z) < .95f
        )
        {
            // Decorative rungs can hide the actual ladder contents from the ordinary visible-surface trace.
            float dx = hit.EndPos.X - view.Eye.X,
                dy = hit.EndPos.Y - view.Eye.Y,
                dz = hit.EndPos.Z - view.Eye.Z,
                length = MathF.Sqrt(dx * dx + dy * dy + dz * dz);
            if (length > 0)
            {
                var end = new Vector(
                    hit.EndPos.X + dx / length * 24,
                    hit.EndPos.Y + dy / length * 24,
                    hit.EndPos.Z + dz / length * 24
                );
                var behind = Trace.TraceEndShape(view.Eye, end, view.Pawn, ladderSurfaceCollision);
                if (
                    LadderPointDetection.SameFace(
                        behind.EndPos.X - hit.EndPos.X,
                        behind.EndPos.Y - hit.EndPos.Y,
                        behind.EndPos.Z - hit.EndPos.Z
                    )
                    && LadderPointDetection.IsLadder(
                        behind.DidHit(),
                        behind.IsAllSolid,
                        TraceEntity(behind) == "player",
                        behind.Normal.Z,
                        true
                    )
                )
                    return FitLadderPoint(view, behind);
            }
        }
        if (
            !LadderPointDetection.IsLadder(
                hit.DidHit(),
                hit.IsAllSolid,
                entity == "player",
                hit.Normal.Z,
                ladderSurface
            )
        )
            return null;
        return FitLadderPoint(view, hit);
    }

    private LadderPick PickLadderPoint(RouteAimView view)
    {
        var automatic = TryPickLadderPoint(view);
        if (automatic != null)
            return automatic;
        var hit = Trace.TraceShape(view.Eye, view.Angles, view.Pawn, placementCollision);
        if (!hit.DidHit() || hit.IsAllSolid || TraceEntity(hit) == "player" || MathF.Abs(hit.Normal.Z) > .5f)
            throw new InvalidOperationException(
                "Aim at the vertical climbing face in the middle of the ladder."
            );
        return FitLadderPoint(view, hit);
    }

    private LadderPick FitLadderPoint(RouteAimView view, TraceResult hit)
    {
        float nx = hit.Normal.X,
            ny = hit.Normal.Y,
            length = MathF.Sqrt(nx * nx + ny * ny);
        if (length < .1f)
            throw new InvalidOperationException("Cannot determine the ladder's facing direction.");
        nx /= length;
        ny /= length;
        var end = hit.EndPos;
        var at = new Vector(end.X + nx * 24, end.Y + ny * 24, end.Z);
        var hull = Trace.TraceHullShape(
            at,
            at,
            new Vector(-16, -16, 0),
            new Vector(16, 16, 72),
            view.Pawn,
            placementCollision
        );
        if (hull.IsAllSolid)
            throw new InvalidOperationException(
                "The ladder point is blocked. Aim at its open climbing face."
            );
        return new(at, MathF.Atan2(-ny, -nx) * 180 / MathF.PI);
    }
}
