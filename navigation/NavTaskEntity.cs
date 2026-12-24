using CounterStrikeSharp.API.Core;
namespace BotNav;
public partial class BotNavPlugin
{
    // TaskType labels
    private static readonly string[] TaskNames =
    {
        "SEEK_AND_DESTROY",                   //  0
        "PLANT_BOMB",                         //  1
        "FIND_TICKING_BOMB",                  //  2
        "DEFUSE_BOMB",                        //  3
        "GUARD_TICKING_BOMB",                 //  4
        "GUARD_BOMB_DEFUSER",                 //  5
        "GUARD_LOOSE_BOMB",                   //  6
        "GUARD_BOMB_ZONE",                    //  7
        "GUARD_INITIAL_ENCOUNTER",            //  8
        "ESCAPE_FROM_BOMB",                   //  9
        "HOLD_POSITION",                      // 10
        "FOLLOW",                             // 11
        "VIP_ESCAPE",                         // 12
        "GUARD_VIP_ESCAPE_ZONE",              // 13
        "COLLECT_HOSTAGES",                   // 14
        "RESCUE_HOSTAGES",                    // 15
        "GUARD_HOSTAGES",                     // 16
        "GUARD_HOSTAGE_RESCUE_ZONE",          // 17
        "MOVE_TO_LAST_KNOWN_ENEMY_POSITION",  // 18
        "MOVE_TO_SNIPER_SPOT",                // 19
        "SNIPING",                            // 20
        "ESCAPE_FROM_FLAMES",                 // 21
    };

    private static string TaskName(int t) =>
        (t >= 0 && t < TaskNames.Length) ? TaskNames[t] : $"#{t}";
}
