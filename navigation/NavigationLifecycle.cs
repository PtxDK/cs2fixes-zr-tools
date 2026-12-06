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
  RegisterSavedRoute();RegisterJumpTools();
  AddCommand("css_zrnavstatus","Report navigation readiness",(p,c)=>{
   if(p!=null&&!AdminManager.PlayerHasPermissions(p,Config.AdminPermission))return;
   c.ReplyToCommand($"[ZRNavigation] move_to={_moveToReady}; paths={NavMem.Ready}; recovery={Config.EnableAutomaticJumpRecovery}; route_active={routeRunning}; bots={Utilities.GetPlayers().Count(x=>x.IsBot)}; input_sequences={jumpSequences.Count}");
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
