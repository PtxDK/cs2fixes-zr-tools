using System.Globalization;
using System.Text.Json;
using CounterStrikeSharp.API;
using CounterStrikeSharp.API.Core;
using CounterStrikeSharp.API.Modules.Commands;
using CounterStrikeSharp.API.Modules.Utils;
using Nvm.Routes;

namespace Nvm.ZRTools;

public sealed partial class ZRTools
{
    private readonly TraceOptions placementCollision = new()
    {
        InteractsAs = Contents.Player,
        InteractsWith = Masks.All,
        InteractsExclude = Contents.Trigger,
    };

    private sealed record RouteAimView(CBasePlayerPawn Pawn, Vector Eye, QAngle Angles);

    private int editorMap;
    private (int Slot, RouteAimView View)? applyingAim;

    // CS2 charges synchronous command work to the client's network budget.
    // Copy the aim now. Trace, save and refresh markers on the game thread next frame.
    private void EditAtAim(CCSPlayerController player, Action<CCSPlayerController> edit)
    {
        if (unloaded || routeMarkersMapChanging)
            return;
        // A human waypoint can delegate to the CT editor within this same edit.
        if (applyingAim?.Slot == player.Slot)
        {
            edit(player);
            return;
        }

        EditSafe(player, () =>
        {
            var view = GetRouteAimView(player);
            var connection = player.UserId;
            var owner = player.SteamID;
            int slot = player.Slot,
                map = editorMap;
            var pawn = view.Pawn.Handle;
            var eye = view.Eye;
            var angles = view.Angles;
            Server.NextFrame(() =>
            {
                if (unloaded || routeMarkersMapChanging || editorMap != map)
                    return;
                var current = Utilities.GetPlayerFromSlot(slot);
                if (
                    current is not { IsValid: true }
                    || connection == null
                    || current.UserId != connection
                    || current.SteamID != owner
                )
                    return;
                EditSafe(current, () =>
                {
                    var camera = GetRouteAimView(current).Pawn;
                    if (camera.Handle != pawn)
                        return;
                    long start = System.Diagnostics.Stopwatch.GetTimestamp();
                    applyingAim = (slot, new RouteAimView(camera, eye, angles));
                    try
                    {
                        edit(current);
                    }
                    finally
                    {
                        applyingAim = null;
                        double ms = System.Diagnostics.Stopwatch.GetElapsedTime(start).TotalMilliseconds;
                        if (ms > 50)
                            Console.WriteLine(
                                $"[ZRPlacement] Slow deferred edit map={Server.MapName} elapsed_ms={ms:F1}"
                            );
                    }
                });
            });
        });
    }

    private RouteAimView GetRouteAimView(CCSPlayerController player)
    {
        if (applyingAim is { } aim && aim.Slot == player.Slot)
            return aim.View;
        var current = player.Pawn.Value;
        var live = player.PlayerPawn.Value;
        var observer = player.ObserverPawn.Value;
        bool controlsLive =
            current is { IsValid: true } && live is { IsValid: true } && current.Handle == live.Handle;
        bool controlsObserver =
            current is { IsValid: true }
            && observer is { IsValid: true }
            && current.Handle == observer.Handle;
        bool roaming =
            observer is { IsValid: true }
            && observer.ObserverServices?.ObserverMode == (byte)ObserverMode_t.OBS_MODE_ROAMING;
        var mode = RouteCameraSelection.Choose(
            controlsLive,
            live is { IsValid: true, LifeState: 0 },
            controlsObserver,
            roaming
        );
        CBasePlayerPawn pawn;
        QAngle angles;
        if (mode == RouteCameraMode.FreeFly)
        {
            pawn = observer!;
            angles = observer!.V_angle;
        }
        else if (mode == RouteCameraMode.Live)
        {
            pawn = live!;
            angles = live!.EyeAngles;
        }
        else
            throw new InvalidOperationException(
                "Use free-fly spectator mode or spawn alive to edit route points."
            );
        var origin = pawn.AbsOrigin;
        if (origin == null)
            throw new InvalidOperationException("Your camera is not ready yet.");
        var eye = new Vector(origin.X, origin.Y, origin.Z + pawn.ViewOffset.Z);
        if (
            !float.IsFinite(eye.X)
            || !float.IsFinite(eye.Y)
            || !float.IsFinite(eye.Z)
            || !float.IsFinite(angles.X)
            || !float.IsFinite(angles.Y)
            || !float.IsFinite(angles.Z)
        )
            throw new InvalidOperationException("Your camera is not ready yet.");
        return new(pawn, eye, new QAngle(angles.X, angles.Y, angles.Z));
    }

    private static string TraceEntity(TraceResult trace)
    {
        var entity = trace.HitEntity();
        return entity.IsValid ? entity.DesignerName : "world/none";
    }

    private static Vector NativePoint(PlacementPoint p) => new(p.X, p.Y, p.Z);

    private PlacementResult SolvePlacement(
        PlacementPoint anchor,
        PlacementPoint eye,
        CBasePlayerPawn? pawn,
        bool crouch = false
    )
    {
        var mins = new Vector(-16, -16, 0);
        var maxs = new Vector(16, 16, crouch ? 54 : 72);
        bool Clear(PlacementPoint p)
        {
            var at = NativePoint(p);
            return !Trace.TraceHullShape(at, at, mins, maxs, pawn, placementCollision).IsAllSolid;
        }
        PlacementSupport Sweep(PlacementPoint a, PlacementPoint b)
        {
            var trace = Trace.TraceHullShape(
                NativePoint(a),
                NativePoint(b),
                mins,
                maxs,
                pawn,
                placementCollision
            );
            var end = trace.EndPos;
            var entity = trace.HitEntity();
            bool player = entity.IsValid && entity.DesignerName == "player";
            return new(trace.DidHit() && !player, trace.IsAllSolid, new(end.X, end.Y, end.Z), trace.Normal.Z);
        }
        bool Visible(PlacementPoint p)
        {
            var trace = Trace.TraceEndShape(
                NativePoint(eye),
                new Vector(p.X, p.Y, p.Z + (crouch ? 27 : 36)),
                pawn,
                placementCollision
            );
            return !trace.IsAllSolid && (!trace.DidHit() || trace.Fraction >= .99f);
        }
        return RoutePlacementSearch.Find(
            anchor,
            Clear,
            Sweep,
            Visible,
            crouch ? .03125f : RoutePlacementSearch.Margin
        );
    }

    private Vector FitRoutePoint(RouteAimView view, Vector aim, bool crouch = false)
    {
        var anchor = new PlacementPoint(aim.X, aim.Y, aim.Z - 2);
        var eye = new PlacementPoint(view.Eye.X, view.Eye.Y, view.Eye.Z);
        var result = SolvePlacement(anchor, eye, view.Pawn, crouch);
        Console.WriteLine(
            "[ZRPlacement] PICK "
                + JsonSerializer.Serialize(
                    new
                    {
                        map = Server.MapName,
                        anchor,
                        result,
                    }
                )
        );
        if (!result.Success)
            throw new InvalidOperationException(
                crouch
                    ? "No room for a crouching bot close to that surface."
                    : "No room for a standing bot close to that surface. Aim a little farther from walls or low ceilings."
            );
        return NativePoint(result.Position);
    }

    // Physics clips can cover the camera. Only marker picking may look through them.
    private TraceResult MarkerSight(RouteAimView v)
    {
        var hit = Trace.TraceShape(v.Eye, v.Angles, v.Pawn, placementCollision);
        if (TraceEntity(hit) != "func_clip_vphysics")
            return hit;
        float yaw = v.Angles.Y * MathF.PI / 180,
            pitch = v.Angles.X * MathF.PI / 180;
        var dir = new Vector(
            MathF.Cos(pitch) * MathF.Cos(yaw),
            MathF.Cos(pitch) * MathF.Sin(yaw),
            -MathF.Sin(pitch)
        );
        var end = v.Eye + dir * 8192f;
        var start = hit.EndPos;
        for (int n = 0; n < 32 && TraceEntity(hit) == "func_clip_vphysics"; n++)
        {
            start = start + dir * 2f;
            hit = Trace.TraceEndShape(start, end, v.Pawn, placementCollision);
        }
        return hit;
    }

    private int AimedSavedRoutePoint(CCSPlayerController player, SavedRouteDraft draft)
    {
        var view = GetRouteAimView(player);
        float yaw = view.Angles.Y * MathF.PI / 180,
            pitch = view.Angles.X * MathF.PI / 180;
        var direction = new PlacementPoint(
            MathF.Cos(pitch) * MathF.Cos(yaw),
            MathF.Cos(pitch) * MathF.Sin(yaw),
            -MathF.Sin(pitch)
        );
        var hit = MarkerSight(view);
        float limit = 8192;
        if (hit.DidHit())
        {
            float x = hit.EndPos.X - view.Eye.X,
                y = hit.EndPos.Y - view.Eye.Y,
                z = hit.EndPos.Z - view.Eye.Z;
            limit = MathF.Min(limit, MathF.Sqrt(x * x + y * y + z * z) + 8);
        }
        var candidates = new List<PlacementPoint>();
        var indices = new List<int>();
        var selected = editingRoutes.TryGetValue(player.SteamID, out string? id)
            ? draft.Routes?.FirstOrDefault(route => route.Id == id)?.Points.ToHashSet()
            : null;
        foreach (
            int i in Enumerable
                .Range(0, draft.Points.Count)
                .OrderByDescending(i => selected?.Contains(i) ?? false)
        )
        {
            var point = DisplayPoint(draft.Points[i]);
            candidates.Add(new(point.X, point.Y, point.Z + 12));
            indices.Add(i);
            if (point.Attack is { } target)
            {
                candidates.Add(new(target.X, target.Y, target.Z));
                indices.Add(i);
            }
        }
        int aimed = RoutePointAim.Pick(new(view.Eye.X, view.Eye.Y, view.Eye.Z), direction, candidates, limit);
        if (aimed >= 0)
            return indices[aimed];
        return hit.DidHit() && !hit.IsAllSolid
            ? NearPoint(draft, new Vector(hit.EndPos.X, hit.EndPos.Y, hit.EndPos.Z + 2), 32)
            : -1;
    }

    private Vector FitRouteMovement(RouteAimView view, Vector aim, ref bool crouch)
    {
        if (crouch)
            return FitRoutePoint(view, aim, true);
        Vector standing;
        try
        {
            standing = FitRoutePoint(view, aim);
        }
        catch (InvalidOperationException)
        {
            var fitted = FitRoutePoint(view, aim, true);
            crouch = true;
            return fitted;
        }
        // Do not turn a tight crawl location into a walk point merely by moving it out from under the roof.
        if (Math.Pow(standing.X - aim.X, 2) + Math.Pow(standing.Y - aim.Y, 2) > 8 * 8)
        {
            try
            {
                var low = FitRoutePoint(view, aim, true);
                if (
                    RoutePlacementSearch.PreferCrouch(
                        new(aim.X, aim.Y, aim.Z),
                        new(standing.X, standing.Y, standing.Z),
                        new(low.X, low.Y, low.Z)
                    )
                )
                {
                    crouch = true;
                    return low;
                }
            }
            catch (InvalidOperationException) { }
        }
        return standing;
    }

    private void PlacementProbeAt(CCSPlayerController? caller, CommandInfo info)
    {
        if (caller != null && !CanManage(caller))
            return;
        if (info.ArgCount != 7)
        {
            info.ReplyToCommand("Usage: css_zr_route_probe_at x y z eyeX eyeY eyeZ");
            return;
        }
        float[] values = new float[6];
        for (int i = 0; i < 6; i++)
            if (
                !float.TryParse(
                    info.GetArg(i + 1),
                    NumberStyles.Float,
                    CultureInfo.InvariantCulture,
                    out values[i]
                )
                || !float.IsFinite(values[i])
                || Math.Abs(values[i]) > 1000000
            )
            {
                info.ReplyToCommand("Invalid coordinates.");
                return;
            }
        // The console can replay a spectator's click even if nobody is alive on a playing team.
        var player = caller
            ?? Utilities
                .GetPlayers()
                .FirstOrDefault(p => p.IsValid && !p.IsBot && !p.IsHLTV && p.Pawn.Value is { IsValid: true });
        var pawn = player?.Pawn.Value;
        var anchor = new PlacementPoint(values[0], values[1], values[2]);
        var eye = new PlacementPoint(values[3], values[4], values[5]);
        var at = new Vector(anchor.X, anchor.Y, anchor.Z + 2);
        if (pawn != null)
        {
            float dx = anchor.X - eye.X,
                dy = anchor.Y - eye.Y,
                dz = anchor.Z - eye.Z;
            var angles = new QAngle(
                -MathF.Atan2(dz, MathF.Sqrt(dx * dx + dy * dy)) * 180 / MathF.PI,
                MathF.Atan2(dy, dx) * 180 / MathF.PI,
                0
            );
            try
            {
                var view = new RouteAimView(pawn, NativePoint(eye), angles);
                var (climb, candidate) = PickRouteInteraction(view);
                Console.WriteLine(
                    $"[ZRPlacement] REPLAY-LADDER at={climb?.Position} yaw={climb?.Yaw} attack={candidate != null}"
                );
                Console.WriteLine(
                    $"[ZRPlacement] REPLAY-ATTACK stand={candidate?.Stand} target={candidate?.Target}"
                );
            }
            catch (InvalidOperationException e)
            {
                Console.WriteLine("[ZRPlacement] REPLAY-ATTACK " + e.Message);
            }
        }
        bool oldSolid = Trace
            .TraceHullShape(at, at, new Vector(-16, -16, 0), new Vector(16, 16, 72), pawn)
            .IsAllSolid;
        var crouched = SolvePlacement(anchor, eye, pawn, true);
        Console.WriteLine(
            "[ZRPlacement] REPLAY-CROUCH "
                + JsonSerializer.Serialize(
                    new
                    {
                        map = Server.MapName,
                        anchor,
                        result = crouched,
                    }
                )
        );
        var result = SolvePlacement(anchor, eye, pawn);
        Console.WriteLine(
            "[ZRPlacement] REPLAY "
                + JsonSerializer.Serialize(
                    new
                    {
                        map = Server.MapName,
                        anchor,
                        oldSolid,
                        result,
                    }
                )
        );
        if (!result.Success)
            foreach (float lift in new[] { 2f, 8, 16, 24, 32, 40, 48, 64, 96, 128 })
            {
                var position = new Vector(anchor.X, anchor.Y, anchor.Z + lift);
                var mins = new Vector(-16, -16, 0);
                var maxs = new Vector(16, 16, 72);
                var fit = Trace.TraceHullShape(position, position, mins, maxs, pawn, placementCollision);
                Console.WriteLine(
                    $"[ZRPlacement] REPLAY-FIT lift={lift}; solid={fit.IsAllSolid}; entity={TraceEntity(fit)}"
                );
                if (!fit.IsAllSolid)
                {
                    var down = Trace.TraceHullShape(
                        position,
                        new Vector(anchor.X, anchor.Y, anchor.Z - 16),
                        mins,
                        maxs,
                        pawn,
                        placementCollision
                    );
                    Console.WriteLine(
                        $"[ZRPlacement] REPLAY-DOWN lift={lift}; solid={down.IsAllSolid}; hit={down.DidHit()}; position={down.EndPos}; normal={down.Normal}"
                    );
                }
            }
    }

    private void PlacementProbe(CCSPlayerController? caller, CommandInfo info)
    {
        if (caller != null && !CanManage(caller))
            return;
        var players =
            caller != null
                ? new[] { caller }
                : Utilities
                    .GetPlayers()
                    .Where(p =>
                        !p.IsBot
                        && !p.IsHLTV
                        && p.IsValid
                        && (
                            info.ArgCount < 2
                            || p.PlayerName.Equals(info.GetArg(1), StringComparison.OrdinalIgnoreCase)
                            || p.SteamID.ToString() == info.GetArg(1)
                        )
                    )
                    .ToArray();
        foreach (var player in players)
        {
            RouteAimView view;
            try
            {
                view = GetRouteAimView(player);
            }
            catch (Exception e)
            {
                info.ReplyToCommand(e.Message);
                continue;
            }
            var pawn = view.Pawn;
            var origin = pawn.AbsOrigin!;
            var eye = view.Eye;
            Console.WriteLine(
                $"[ZRPlacement] PLAYER name={player.PlayerName}; steam={player.SteamID}; map={Server.MapName}; camera={pawn.DesignerName}; feet={origin}; eye={eye}; angles={view.Angles}"
            );
            var aimed = Trace.TraceShape(eye, view.Angles, pawn);
            ProbeSurface("aim-default", aimed, pawn);
            var filtered = Trace.TraceShape(eye, view.Angles, pawn, placementCollision);
            ProbeSurface("aim-player", filtered, pawn);
            var feet = Trace.TraceEndShape(
                new Vector(origin.X, origin.Y, origin.Z + 16),
                new Vector(origin.X, origin.Y, origin.Z - 64),
                pawn,
                placementCollision
            );
            ProbeSurface("under-feet", feet, pawn);
        }
        info.ReplyToCommand("[ZRTools] Placement probe logged; no route points changed.");
    }

    private void ProbeSurface(string label, TraceResult hit, CBasePlayerPawn pawn)
    {
        Console.WriteLine(
            $"[ZRPlacement] SURFACE label={label}; hit={hit.DidHit()}; solid={hit.IsAllSolid}; end={hit.EndPos}; normal={hit.Normal}; fraction={hit.Fraction:F4}; entity={TraceEntity(hit)}"
        );
        if (!hit.DidHit() || hit.IsAllSolid)
            return;
        var o = pawn.AbsOrigin!;
        var resolved = SolvePlacement(
            new(hit.EndPos.X, hit.EndPos.Y, hit.EndPos.Z),
            new(o.X, o.Y, o.Z + pawn.ViewOffset.Z),
            pawn
        );
        Console.WriteLine(
            "[ZRPlacement] RESOLVED " + JsonSerializer.Serialize(new { label, result = resolved })
        );
        var p = hit.EndPos;
        var mins = new Vector(-16, -16, 0);
        var maxs = new Vector(16, 16, 72);
        var cr = SolvePlacement(new(p.X, p.Y, p.Z), new(o.X, o.Y, o.Z + pawn.ViewOffset.Z), pawn, true);
        Console.WriteLine(
            "[ZRPlacement] CROUCH-RESOLVED " + JsonSerializer.Serialize(new { label, result = cr })
        );
        foreach (float h in new[] { 36f, 48, 54 })
        foreach (var pos in new[] { new Vector(p.X, p.Y, p.Z + 2), new Vector(o.X, o.Y, o.Z) })
        {
            var hull = new Vector(16, 16, h);
            var fit = Trace.TraceHullShape(pos, pos, mins, hull, pawn, placementCollision);
            var down = Trace.TraceHullShape(
                pos,
                new Vector(pos.X, pos.Y, pos.Z - 16),
                mins,
                hull,
                pawn,
                placementCollision
            );
            var sight = Trace.TraceEndShape(
                new Vector(o.X, o.Y, o.Z + pawn.ViewOffset.Z),
                new Vector(pos.X, pos.Y, pos.Z + h / 2),
                pawn,
                placementCollision
            );
            Console.WriteLine(
                $"[ZRPlacement] CROUCH-FIT label={label}; height={h}; pos={pos}; solid={fit.IsAllSolid}; down_hit={down.DidHit()}; down_solid={down.IsAllSolid}; down_end={down.EndPos}; down_normal={down.Normal.Z}; sight={sight.Fraction}; sight_solid={sight.IsAllSolid}"
            );
        }
        foreach (float lift in new[] { 2f, 4, 8, 12, 16, 24, 32 })
        {
            var at = new Vector(p.X, p.Y, p.Z + lift);
            var old = Trace.TraceHullShape(at, at, mins, maxs, pawn);
            var filtered = Trace.TraceHullShape(at, at, mins, maxs, pawn, placementCollision);
            Console.WriteLine(
                $"[ZRPlacement] FIT label={label}; lift={lift}; old_solid={old.IsAllSolid}; player_solid={filtered.IsAllSolid}; entity={TraceEntity(filtered)}"
            );
            if (!filtered.IsAllSolid)
            {
                var down = Trace.TraceHullShape(
                    at,
                    new Vector(p.X, p.Y, p.Z - 16),
                    mins,
                    maxs,
                    pawn,
                    placementCollision
                );
                Console.WriteLine(
                    $"[ZRPlacement] DOWN label={label}; lift={lift}; hit={down.DidHit()}; solid={down.IsAllSolid}; end={down.EndPos}; normal={down.Normal}; fraction={down.Fraction:F4}"
                );
            }
        }
    }
}
