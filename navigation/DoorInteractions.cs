using CounterStrikeSharp.API.Core;

namespace BotNav;

public partial class BotNavPlugin
{
    private readonly record struct DoorInfo(bool Blocking, bool UseAllowed, bool Locked, string State);

    private static bool TryDoor(CBaseEntity? entity, out DoorInfo info)
    {
        info = default;
        if (entity is not { IsValid: true })
            return false;
        try
        {
            if (entity.DesignerName.StartsWith("func_door", StringComparison.Ordinal))
            {
                var door = entity.As<CBaseDoor>();
                int state = (int)door.Toggle_state;
                info = new(state != 0, state == 1, door.Locked, door.Toggle_state.ToString());
                return true;
            }
            if (entity.DesignerName == "prop_door_rotating")
            {
                var door = entity.As<CBasePropDoor>();
                int state = (int)door.DoorState;
                info = new(state != 2, state is 0 or 4, door.Locked, door.DoorState.ToString());
                return true;
            }
        }
        catch (Exception)
        {
            return false;
        }
        return false;
    }
}
