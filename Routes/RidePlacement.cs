using CounterStrikeSharp.API.Core;
using CounterStrikeSharp.API.Modules.Utils;
using Nvm.Routes;

namespace Nvm.ZRTools;

public sealed partial class ZRTools
{
    private readonly Dictionary<RideAnchor, uint> visiblePlatforms = new();
    private readonly List<Action> movingMarkers = new();

    private SavedRoutePoint DisplayPoint(SavedRoutePoint p)
    {
        if (p.Movement != "ride" || p.Ride is not { } ride)
            return p;
        if (
            !visiblePlatforms.TryGetValue(ride, out uint handle)
            || MovingPlatform.Position(handle, ride) is not { } at
        )
        {
            if (MovingPlatform.Find(ride) is not { } mover)
                return p;
            visiblePlatforms[ride] = handle = mover.EntityHandle.Raw;
            if (MovingPlatform.Position(handle, ride) is not { } position)
                return p;
            at = position;
        }
        return p with { X = at.X, Y = at.Y, Z = at.Z };
    }

    private RideAnchor? PickRide(RouteAimView view, bool explicitPick = false)
    {
        var hit = Trace.TraceShape(view.Eye, view.Angles, view.Pawn, placementCollision);
        if (
            !hit.DidHit()
            || hit.IsAllSolid
            || hit.Normal.Z < .65f
            || hit.HitEntity() is not { IsValid: true } entity
        )
            return null;
        if (
            !RouteWait.Platform(entity.DesignerName)
            || (!explicitPick && entity.DesignerName is not ("func_tracktrain" or "func_movelinear"))
        )
            return null;
        return MovingPlatform.At(entity.As<CBaseEntity>(), hit.EndPos);
    }

    private void AttachRide(CCSPlayerController player, string number) => EditSafe(player, () =>
        {
            var draft = ReadEditor();
            if (
                !int.TryParse(number.TrimStart('#'), out int n)
                || n < 1
                || n > draft.Points.Count
                || draft.Points[n - 1].Movement != "ride"
            )
                throw new InvalidOperationException(
                    "Aim at a platform top and use !zrride <existing RIDE number>."
                );
            var anchor = PickRide(GetRouteAimView(player), true)
                ?? throw new InvalidOperationException("Aim at the top of a uniquely named moving platform.");
            SaveRide(player, draft, n - 1, anchor);
        });

    // A lift can be many floors away from the original boarding position.
    // Reuse a single unbound marker directly under the crosshair, never a branch guess.
    private bool TryBindRide(CCSPlayerController player, SavedRouteDraft draft)
    {
        var view = GetRouteAimView(player);
        if (PickRide(view) is not { } anchor)
            return false;
        var at = AimFloor(view);
        int found = -1;
        for (int i = 0; i < draft.Points.Count; i++)
        {
            var point = draft.Points[i];
            if (
                point.Movement != "ride"
                || point.Ride != null
                || Math.Pow(point.X - at.X, 2) + Math.Pow(point.Y - at.Y, 2) > 32 * 32
            )
                continue;
            if (found >= 0)
                throw new InvalidOperationException("Multiple boarding points here. Use !zrride <number>.");
            found = i;
        }
        if (found < 0)
            return false;
        SaveRide(player, draft, found, anchor);
        return true;
    }

    private void SaveRide(CCSPlayerController player, SavedRouteDraft draft, int index, RideAnchor anchor)
    {
        draft.Points[index] = draft.Points[index] with { Ride = anchor, MapVersion = CurrentPlacement() };
        CommitEditor(draft);
        player.PrintToChat(
            ChatText.AdminPrefix
                + $"RIDE #{index + 1} attached to {anchor.EntityName}. Boarding position preserved."
        );
    }
}
