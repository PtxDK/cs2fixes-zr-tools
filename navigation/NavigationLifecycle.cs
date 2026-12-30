using CounterStrikeSharp.API;
using CounterStrikeSharp.API.Core;
using CounterStrikeSharp.API.Modules.Admin;
using Nvm.Routes;

namespace BotNav;

public partial class BotNavPlugin
{
    private void RegisterNavigationTools()
    {
        RegisterListener<Listeners.OnTick>(ApplyMovementInputs);
        RegisterEventHandler<EventRoundStart>(OnNavigationRoundStart);
        RegisterRunTelemetry();
        RegisterJumpDemonstrations();
        RegisterMovementDemonstrations();
        RegisterIdleRespawnRecovery();
        RegisterSavedRoute();
        RegisterJumpTools();
        RegisterAutomaticRoutes();
        RegisterCustomNavSelection();
        RegisterLadderGuidance();
        RegisterCrouchGuidance();
        RegisterCornerSteering();
        AddCommand("css_zr_route_recovery_status", "Server console bounded route recovery state", (p, c) =>
        {
            if (p != null)
                return;
            foreach (var route in automaticRoutes.Values)
                if (route.Bot.IsValid)
                    c.ReplyToCommand(
                        $"[ZRNavigation] recovery_bot={route.Bot.PlayerName}; target={route.Cursor.TargetIndex + 1}; progress_target={route.Cursor.ProgressTarget + 1}; backward_limit={GraphCursor.BackwardPointLimit}; allowed_backward_points={string.Join(',', route.Cursor.BackwardWindow.OrderBy(n => n).Select(n => n + 1))}"
                    );
        });
        AddCommand("css_zrnavstatus", "Report navigation readiness", (p, c) =>
        {
            if (p != null && !AdminManager.PlayerHasPermissions(p, Config.AdminPermission))
                return;
            c.ReplyToCommand(
                $"[ZRNavigation] move_to={_moveToReady}; paths={NavMem.Ready}; recovery={Config.EnableAutomaticJumpRecovery}; route_active={soloTrial != null}; automatic_routes={automaticRoutes.Count}; auto_enabled={Config.EnableAutomaticSavedRoutes}; bots={Utilities.GetPlayers().Count(x => x.IsBot)}; input_sequences={jumpSequences.Count}; followers={followers.Count}"
            );
            if (p == null)
                foreach (var leader in followTrails.Values)
                    c.ReplyToCommand(
                        $"[ZRNavigation] follow_bot={leader.BotName}; mode={leader.Mode}; distance={leader.Distance:F0}; height={leader.Height:F0}; trail={leader.Count}"
                    );
            if (p == null)
                foreach (var bot in Utilities.GetPlayers().Where(b => b.IsBot))
                    if (bot.PlayerPawn.Value is { IsValid: true } pawn && pawn.Bot is { } native)
                        c.ReplyToCommand(
                            $"[ZRNavigation] bot={bot.PlayerName}; team={bot.TeamNum}; running={native.IsRunning}; crouching={native.IsCrouching}; walk_button={(native.ButtonFlags & (1UL << 16)) != 0}; water_level={pawn.WaterLevel:F2}; old_water={OldWaterLevel(pawn)}; water_touch={pawn.WaterTouch}; flags={pawn.Flags}; move_type={pawn.MoveType}; input={native.ForwardSpeed:F1},{native.LeftSpeed:F1}; speed_xy={Math.Sqrt(pawn.AbsVelocity.X * pawn.AbsVelocity.X + pawn.AbsVelocity.Y * pawn.AbsVelocity.Y):F1}; position={pawn.AbsOrigin}"
                        );
        });
        AddCommand("css_zrnavstop", "Stop the admin route run", (p, c) =>
        {
            if (p == null || AdminManager.PlayerHasPermissions(p, Config.AdminPermission))
                EndRoute();
        });
        RegisterListener<Listeners.OnMapEnd>(EndRoute);
    }

    // Keep expensive decisions in TickAutomaticRoutes (250 ms). Apply sustained
    // input in this order so a platform hold can override a jump on the same tick.
    private void ApplyMovementInputs()
    {
        FireTakeoffs();
        ApplyJumpPulse();
        ApplyRunningAndCombat();
        ApplyLadderInput();
        ApplyCrouchInput();
        ApplyCornerInput();
        ApplySlowInput();
        ApplyWaitInput();
    }

    private HookResult OnNavigationRoundStart(EventRoundStart round, GameEventInfo info)
    {
        followers.Clear();
        followTrails.Clear();
        ClearStuckWatches();
        CancelJumpPulses();
        ClearSwimming();
        ClearBreakables();
        ClearCrouches();
        ClearLadderGuidance();
        ClearSlowGuidance();
        pendingTakeoffs.Clear();
        cornerInputs.Clear();
        cornerNotes.Clear();
        stackWindows.Clear();
        decks.Clear();
        automaticRoutes.Clear();
        automaticRouteError = "";
        return HookResult.Continue;
    }
}
