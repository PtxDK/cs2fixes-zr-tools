using CounterStrikeSharp.API;
using CounterStrikeSharp.API.Core;
using CounterStrikeSharp.API.Modules.Utils;

namespace Nvm.Routes;

// Only named, unambiguous movers can be looked up again on a different round.
internal static class MovingPlatform
{
    internal static CBaseEntity? Find(RideAnchor anchor)
    {
        if (!RouteWait.Platform(anchor.EntityClass) || string.IsNullOrWhiteSpace(anchor.EntityName))
            return null;
        CBaseEntity? result = null;
        foreach (var e in Utilities.FindAllEntitiesByDesignerName<CBaseEntity>(anchor.EntityClass))
        {
            if (!e.IsValid || e.DesignerName != anchor.EntityClass || e.Entity?.Name != anchor.EntityName)
                continue;
            if (result != null)
                return null;
            result = e;
        }
        return result;
    }

    internal static RideAnchor? At(CBaseEntity entity, Vector hit)
    {
        if (
            entity.Entity?.Name is not { Length: > 0 } name
            || entity.AbsOrigin is not { } o
            || entity.AbsRotation is not { } angles
        )
            return null;
        var (x, y) = RideAnchor.Rotate(hit.X - o.X, hit.Y - o.Y, -angles.Y);
        var anchor = new RideAnchor(entity.DesignerName, name, x, y, hit.Z - o.Z);
        return Find(anchor)?.EntityHandle.Raw == entity.EntityHandle.Raw ? anchor : null;
    }

    internal static Vector? Position(uint handle, RideAnchor anchor)
    {
        var entity = new CHandle<CBaseEntity>(handle).Value;
        if (entity is not { IsValid: true, AbsOrigin: { } o, AbsRotation: { } angles })
            return null;
        var (x, y) = RideAnchor.Rotate(anchor.X, anchor.Y, angles.Y);
        return new Vector(o.X + x, o.Y + y, o.Z + anchor.Z);
    }
}
