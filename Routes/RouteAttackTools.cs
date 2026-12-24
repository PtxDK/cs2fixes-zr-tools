using CounterStrikeSharp.API.Core;
using CounterStrikeSharp.API.Modules.Utils;
using Nvm.Routes;

namespace Nvm.ZRTools;

public sealed partial class ZRTools
{
    private sealed record AttackPlacement(Vector Stand, AttackTarget Target);

    private AttackPlacement? TryPickAttackPoint(RouteAimView view)
    {
        var hit = Trace.TraceShape(view.Eye, view.Angles, view.Pawn, placementCollision);
        var raw = hit.HitEntity();
        if (!hit.DidHit() || hit.IsAllSolid || !raw.IsValid || raw.DesignerName == "player")
            return null;
        var entity = raw.As<CBaseEntity>();
        if (!RouteAttack.AutoDetectSurface(entity.DesignerName, entity.TakesDamage, hit.Normal.Z))
            return null;
        try
        {
            return PickAttackPoint(view);
        }
        catch (InvalidOperationException)
        {
            return null;
        }
    }

    private AttackPlacement PickAttackPoint(RouteAimView view)
    {
        var hit = Trace.TraceShape(view.Eye, view.Angles, view.Pawn, placementCollision);
        var entity = hit.HitEntity();
        if (
            !hit.DidHit()
            || hit.IsAllSolid
            || !entity.IsValid
            || entity.DesignerName == "player"
            || entity.DesignerName == "worldspawn"
        )
            throw new InvalidOperationException("Aim directly at the entity that bots should knife.");
        var end = hit.EndPos;
        float nx = hit.Normal.X,
            ny = hit.Normal.Y,
            length = MathF.Sqrt(nx * nx + ny * ny);
        if (length < .1f)
        {
            nx = view.Eye.X - end.X;
            ny = view.Eye.Y - end.Y;
            length = MathF.Sqrt(nx * nx + ny * ny);
        }
        if (length < .01f)
            throw new InvalidOperationException(
                "Aim at the side of the breakable so bots have a standing side."
            );
        nx /= length;
        ny /= length;
        float x = end.X + nx * 54,
            y = end.Y + ny * 54;
        var floor = Trace.TraceEndShape(
            new Vector(x, y, end.Z + 24),
            new Vector(x, y, end.Z - RouteAttack.FloorSearchDepth),
            view.Pawn,
            placementCollision
        );
        if (!floor.DidHit() || floor.IsAllSolid || floor.Normal.Z < .5f || TraceEntity(floor) == "player")
            throw new InvalidOperationException(
                "No walkable floor on this side of the object. Aim lower or at another face."
            );
        var stand = FitRoutePoint(view, new Vector(floor.EndPos.X, floor.EndPos.Y, floor.EndPos.Z + 2));
        if (!RouteAttack.KnifeHeight(stand.Z, end.Z))
        {
            // A tall or tilted panel can be hundreds of units above the floor at the click.
            // Only accept a reachable contact on the exact same entity, never a wall behind it.
            var eye = new Vector(stand.X, stand.Y, stand.Z + 64);
            foreach (float height in new[] { 64f, 48f, 80f, 32f, 96f })
            {
                var contact = Trace.TraceEndShape(
                    eye,
                    new Vector(end.X - nx * 64, end.Y - ny * 64, stand.Z + height),
                    view.Pawn,
                    placementCollision
                );
                if (!contact.DidHit() || contact.IsAllSolid)
                    continue;
                var other = contact.HitEntity();
                var at = contact.EndPos;
                if (
                    !other.IsValid
                    || other.Handle != entity.Handle
                    || !RouteAttack.KnifeHeight(stand.Z, at.Z)
                )
                    continue;
                float dx = at.X - stand.X,
                    dy = at.Y - stand.Y;
                if (dx * dx + dy * dy < 24 * 24 || dx * dx + dy * dy > 80 * 80)
                    continue;
                return new(stand, new(at.X, at.Y, at.Z, entity.DesignerName, entity.Entity?.Name ?? ""));
            }
            // A breakable mounted on a raised ladder may need another player to drop it.
            // Preserve the actual panel rather than binding the attack to the wall below it.
            if (RouteAttack.RaisedBreakable(entity.DesignerName, stand.Z, end.Z))
            {
                var raised = Trace.TraceEndShape(
                    eye,
                    new Vector(end.X - nx * 8, end.Y - ny * 8, end.Z + 8),
                    view.Pawn,
                    placementCollision
                );
                if (
                    raised.DidHit()
                    && !raised.IsAllSolid
                    && raised.HitEntity().IsValid
                    && raised.HitEntity().Handle == entity.Handle
                )
                    return new(
                        stand,
                        new(end.X, end.Y, end.Z, entity.DesignerName, entity.Entity?.Name ?? "")
                    );
            }
            throw new InvalidOperationException(
                "No reachable knife contact on that object. Aim closer to its base."
            );
        }
        return new(stand, new(end.X, end.Y, end.Z, entity.DesignerName, entity.Entity?.Name ?? ""));
    }

    private static void WarnRaisedAttack(CCSPlayerController p, AttackPlacement? pick)
    {
        if (pick != null && RouteAttack.RaisedBreakable(pick.Target.EntityClass, pick.Stand.Z, pick.Target.Z))
            p.PrintToChat(
                ChatText.AdminPrefix
                    + "Raised breakable above knife reach. Bots need the obstacle lowered or broken."
            );
    }

    private void SetAttackPoint(CCSPlayerController p, SavedRouteDraft draft, int node, AttackTarget? target)
    {
        string before = EditorSnapshot(draft);
        draft.Points[node] = draft.Points[node] with
        {
            Movement = target == null ? "walk" : "attack",
            Attack = target,
        };
        CommitEditor(draft);
        string after = EditorSnapshot(draft);
        foreach (var cursor in routeInsertions.Values.Where(c => c.Expected == before))
        {
            cursor.Expected = after;
            cursor.History.Clear();
        }
        p.PrintToChat(
            ChatText.AdminPrefix
                + $"Point #{node + 1}: {(target == null ? "WALK" : "ATTACK")}."
                + (
                    target == null
                        ? ""
                        : " Add more attack points for this blockade, then a normal continuation beyond it."
                )
        );
    }

    private void ClearAimedAttackPoint(CCSPlayerController p) => EditSafe(p, () =>
        {
            var d = ReadEditor();
            int node = NearPoint(d, AimFloor(p), 64);
            if (node < 0 || d.Points[node].Movement != "attack")
                throw new InvalidOperationException("Aim at an attack marker.");
            SetAttackPoint(p, d, node, null);
        });

    private void RegisterAttackPointCommands()
    {
        foreach (string command in new[] { "css_zr_route_attack", "css_zrrouteattack" })
            AddCommand(command, "Add an attack point on the aimed breakable", (p, c) =>
            {
                if (p != null)
                    AddRoutePoint(p, attack: true);
            });
        foreach (string command in new[] { "css_zr_route_attack_clear", "css_zrrouteattackclear" })
            AddCommand(command, "Restore an aimed attack point to normal walking", (p, c) =>
            {
                if (p != null)
                    ClearAimedAttackPoint(p);
            });
    }
}
