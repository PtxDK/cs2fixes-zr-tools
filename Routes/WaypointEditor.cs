using CounterStrikeSharp.API.Core;
using CounterStrikeSharp.API.Modules.Utils;
using Nvm.Routes;

namespace Nvm.ZRTools;

public sealed partial class ZRTools
{
    // Route actions are per-editor intents, never movement types in the saved graph.
    private sealed record PointCycle(
        int Point,
        WaypointAction State,
        SavedRoutePoint Original,
        string Expected
    );

    private readonly Dictionary<ulong, PointCycle> pointCycles = new();

    private void ResetCycle(ulong id)
    {
        if (pointCycles.Remove(id))
            routeMarkersDirty = true;
    }

    private void CycleWaypoint(CCSPlayerController p, SavedRouteDraft draft, int point)
    {
        string before = EditorSnapshot(draft);
        var saved = draft.Points[point];
        if (detachedStarts.TryGetValue(KeyOf(saved), out var detached))
        {
            RestoreStart(p, draft, point, detached);
            return;
        }
        var cycle = pointCycles.GetValueOrDefault(p.SteamID);
        if (cycle?.Point != point || cycle.Expected != before)
            cycle = new(point, WaypointCycle.FromMovement(saved.Movement), saved, before);
        AttackPlacement? pick = null;
        if (cycle.State == WaypointAction.Jump)
        {
            var view = GetRouteAimView(p);
            var hit = Trace.TraceShape(view.Eye, view.Angles, view.Pawn, placementCollision);
            var raw = hit.HitEntity();
            if (
                hit.DidHit()
                && !hit.IsAllSolid
                && raw.IsValid
                && RouteAttack.AutoDetect(raw.DesignerName, raw.As<CBaseEntity>().TakesDamage)
            )
            {
                try
                {
                    pick = PickAttackPoint(view);
                }
                catch (InvalidOperationException e)
                {
                    p.PrintToChat(ChatText.AdminPrefix + "ATTACK unavailable. " + e.Message);
                }
            }
        }
        var next = WaypointCycle.Next(cycle.State, pick != null);
        string label = WaypointCycle.ActionLabel(next);
        draft.Points[point] =
            pick != null
                ? saved with
                {
                    X = pick.Stand.X,
                    Y = pick.Stand.Y,
                    Z = pick.Stand.Z,
                    Movement = "attack",
                    LadderYaw = null,
                    Attack = pick.Target,
                    Ride = null,
                }
            : next == WaypointAction.Branch ? cycle.Original
            : cycle.Original with
            {
                Movement = WaypointCycle.SavedMovement(next, cycle.Original.Movement),
                LadderYaw = null,
                Attack = null,
                Ride =
                    next == WaypointAction.Ride
                        ? PickRide(GetRouteAimView(p), true) ?? cycle.Original.Ride
                        : null,
            };
        if (next == WaypointAction.NewRoute)
        {
            DetachStart(p, draft, point);
            return;
        }
        if (draft.Points[point] != saved)
            CommitEditor(draft);
        string after = EditorSnapshot(draft);
        foreach (var cursor in routeInsertions.Values.Where(c => c.Expected == before))
        {
            cursor.Expected = after;
            cursor.History.Clear();
        }
        pointCycles[p.SteamID] = cycle with { State = next, Expected = after };
        routeMarkersDirty = true;
        if (label.Length > 0)
        {
            p.PrintToChat(
                ChatText.AdminPrefix
                    + $"#{point + 1} {label}. "
                    + "Place a point to branch from here."
                    + " Click here again to cycle."
            );
            return;
        }
        p.PrintToChat(
            ChatText.AdminPrefix
                + $"Point #{point + 1}: {draft.Points[point].Movement.ToUpperInvariant()}."
                + (draft.Points[point].Ride is { } anchor ? $" Attached to {anchor.EntityName}." : "")
                + WaypointCycle.Hint(next)
        );
    }

    private void CycleAimedWaypoint(CCSPlayerController p) => EditSafe(p, () =>
        {
            var draft = ReadEditor();
            int point = AimedSavedRoutePoint(p, draft);
            if (point < 0)
                throw new InvalidOperationException("Aim at an existing route point marker.");
            CycleWaypoint(p, draft, point);
        });
}
