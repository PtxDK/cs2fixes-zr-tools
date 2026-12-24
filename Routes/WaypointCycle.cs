namespace Nvm.Routes;

// Branch and NewRoute are editor choices. Neither is written as a movement.
internal enum WaypointAction
{
    Walk,
    Jump,
    Attack,
    Slow,
    Wait,
    Stack,
    Ride,
    Crouch,
    Lock,
    Try,
    Ladder,
    Branch,
    NewRoute,
}

internal static class WaypointCycle
{
    public static WaypointAction FromMovement(string movement) =>
        Enum.Parse<WaypointAction>(movement, ignoreCase: true);

    public static WaypointAction Next(WaypointAction action, bool attackAvailable = false) =>
        action switch
        {
            WaypointAction.Jump when attackAvailable => WaypointAction.Attack,
            WaypointAction.Jump or WaypointAction.Attack => WaypointAction.Slow,
            WaypointAction.Slow => WaypointAction.Wait,
            WaypointAction.Wait => WaypointAction.Stack,
            WaypointAction.Stack => WaypointAction.Ride,
            WaypointAction.Ride => WaypointAction.Crouch,
            WaypointAction.Crouch => WaypointAction.Lock,
            WaypointAction.Lock => WaypointAction.Try,
            WaypointAction.Try => WaypointAction.Branch,
            WaypointAction.Branch => WaypointAction.NewRoute,
            WaypointAction.NewRoute => WaypointAction.Walk,
            WaypointAction.Walk or WaypointAction.Ladder => WaypointAction.Jump,
            _ => throw new ArgumentOutOfRangeException(nameof(action)),
        };

    public static bool StartsBranch(WaypointAction action) =>
        action is WaypointAction.Try or WaypointAction.Branch;

    public static string SavedMovement(WaypointAction action, string original) =>
        action switch
        {
            WaypointAction.NewRoute => "walk",
            WaypointAction.Branch => original,
            _ => action.ToString().ToLowerInvariant(),
        };

    public static string ActionLabel(WaypointAction action) =>
        action == WaypointAction.Branch ? "BRANCH" : "";

    public static string Hint(WaypointAction action) =>
        action switch
        {
            WaypointAction.Try =>
                " Place the next waypoint to branch here. Bots return after 6s stalled. Click here again to cycle.",
            WaypointAction.Jump =>
                " Place this before the obstacle. The next point sets the landing direction.",
            WaypointAction.Slow => " Hold walk from the incoming midpoint to the outgoing midpoint.",
            WaypointAction.Wait => " Stand still here until the next point is nearby and the exit is clear.",
            WaypointAction.Lock => " Ignore visible humans on the way here and through the next point.",
            WaypointAction.Ride => " Hold still on a platform until the next point is safe to reach.",
            WaypointAction.Stack => " Wait together for 20 seconds from first arrival, then resume normally.",
            WaypointAction.Crouch => " Crouch through this point and its continuation.",
            _ => "",
        };
}
