using Nvm.Routes;
using CounterStrikeSharp.API;
using CounterStrikeSharp.API.Core;
using CounterStrikeSharp.API.Modules.Admin;
namespace BotNav;
public partial class BotNavPlugin {
 private CCSPlayerController? routeBot;
 private bool routeRunning;
 private string savedMode="normal",savedJoin="any";
 private CounterStrikeSharp.API.Modules.Timers.Timer? sampleTimer,spawnTimer;
 private int routeRun;
 private void RegisterNavigationTools(){
  RegisterRunTelemetry();RegisterJumpDemonstrations();RegisterMovementDemonstrations();RegisterIdleRespawnRecovery();RegisterSavedRoute();RegisterJumpTools();RegisterAutomaticRoutes();RegisterCustomNavSelection();RegisterZombieRunning();RegisterLadderGuidance();RegisterCrouchGuidance();RegisterCornerSteering();RegisterSlowGuidance();RegisterWaitGuidance();
  AddCommand("css_zr_route_recovery_status","Server console bounded route recovery state",(p,c)=>{if(p!=null)return;foreach(var route in automaticRoutes.Values)if(route.Bot.IsValid)c.ReplyToCommand($"[ZRNavigation] recovery_bot={route.Bot.PlayerName}; target={route.Cursor.TargetIndex+1}; progress_target={route.Cursor.ProgressTarget+1}; backward_limit={GraphCursor.BackwardPointLimit}; allowed_backward_points={string.Join(',',route.Cursor.BackwardWindow.OrderBy(n=>n).Select(n=>n+1))}");});
  AddCommand("css_zrnavstatus","Report navigation readiness",(p,c)=>{
   if(p!=null&&!AdminManager.PlayerHasPermissions(p,Config.AdminPermission))return;
   c.ReplyToCommand($"[ZRNavigation] move_to={_moveToReady}; paths={NavMem.Ready}; recovery={Config.EnableAutomaticJumpRecovery}; route_active={routeRunning}; automatic_routes={automaticRoutes.Count}; auto_enabled={Config.EnableAutomaticSavedRoutes}; bots={Utilities.GetPlayers().Count(x=>x.IsBot)}; input_sequences={jumpSequences.Count}");
   if(p==null)foreach(var bot in Utilities.GetPlayers().Where(b=>b.IsBot))if(bot.PlayerPawn.Value is {IsValid:true} pawn&&pawn.Bot is {} native)c.ReplyToCommand($"[ZRNavigation] bot={bot.PlayerName}; team={bot.TeamNum}; running={native.IsRunning}; crouching={native.IsCrouching}; walk_button={(native.ButtonFlags&(1UL<<16))!=0}; water_level={pawn.WaterLevel:F2}; old_water={OldWaterLevel(pawn)}; water_touch={pawn.WaterTouch}; flags={pawn.Flags}; move_type={pawn.MoveType}; input={native.ForwardSpeed:F1},{native.LeftSpeed:F1}; speed_xy={Math.Sqrt(pawn.AbsVelocity.X*pawn.AbsVelocity.X+pawn.AbsVelocity.Y*pawn.AbsVelocity.Y):F1}; position={pawn.AbsOrigin}");
  });
  AddCommand("css_zrnavstop","Stop the admin route run",(p,c)=>{if(p==null||AdminManager.PlayerHasPermissions(p,Config.AdminPermission))EndRoute();});
  RegisterListener<Listeners.OnMapEnd>(EndRoute);
 }
 private void EndRoute(){
  if(!routeRunning)return;routeRunning=false;
  spawnTimer?.Kill();sampleTimer?.Kill();spawnTimer=null;sampleTimer=null;
  if(routeBot is {IsValid:true} bot){
   Release(bot.Slot);
   if(Config.RemoveRouteBotOnFinish&&bot.UserId is int id){int remaining=Math.Max(0,Utilities.GetPlayers().Count(p=>p.IsBot)-1);Server.ExecuteCommand($"kickid {id}; bot_quota {remaining}");}
  }else Server.ExecuteCommand("bot_quota 0");
  Server.ExecuteCommand("bot_quota_mode "+savedMode);Server.ExecuteCommand("bot_join_team "+savedJoin);routeBot=null;
  Server.PrintToChatAll(" \u0004[Zombie:Reborn]\u0001 [Bots] Route run ended.");Console.WriteLine("[ZRNavigation] Route ended.");
 }
}
