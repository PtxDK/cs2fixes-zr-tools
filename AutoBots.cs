using CounterStrikeSharp.API;
using CounterStrikeSharp.API.Core;
using CounterStrikeSharp.API.Modules.Commands;
using CounterStrikeSharp.API.Modules.Cvars;
using CounterStrikeSharp.API.Modules.Timers;
namespace Nvm.ZRTools;
public sealed partial class ZRTools {
 private bool autoBotsEnabled,autoBotsRegistered;
 private CounterStrikeSharp.API.Modules.Timers.Timer? autoBotTimer;
 private int lastAutoHumans=-1,lastAutoTarget=-1;
 private void RegisterAutoBots(){
  autoBotsRegistered=true;autoBotsEnabled=Config.AutoBotsEnabled;
  AddCommand("zr_auto_bots","Automatic bot population: zr_auto_bots [0|1]",AutoBotsCommand);
  AddCommand("css_zrautobots","Query/toggle automatic bot population",AutoBotsCommand);
  RegisterListener<Listeners.OnClientPutInServer>(_=>Server.NextWorldUpdate(ReconcileAutoBots));
  RegisterListener<Listeners.OnClientDisconnectPost>(_=>Server.NextWorldUpdate(ReconcileAutoBots));
  RegisterListener<Listeners.OnMapStart>(_=>{lastAutoHumans=lastAutoTarget=-1;Server.NextWorldUpdate(ReconcileAutoBots);});
  autoBotTimer=AddTimer(1,ReconcileAutoBots,TimerFlags.REPEAT);
 }
 private int AutoHumanCount()=>Utilities.GetPlayers().Count(p=>p.IsValid&&!p.IsBot&&!p.IsHLTV&&p.SteamID!=0&&p.Connected==PlayerConnectedState.Connected);
 private void AutoBotsCommand(CCSPlayerController? player,CommandInfo info){
  if(player!=null&&!CanManage(player)){info.ReplyToCommand(ChatText.Error("You do not have permission to change auto bots."));return;}
  if(info.ArgCount>1){
   string value=info.GetArg(1).ToLowerInvariant();
   if(value is not ("0" or "1" or "true" or "false")){info.ReplyToCommand("Usage: zr_auto_bots [0|1]");return;}
   SetAutoBots(value is "1" or "true");
  }
  int humans=AutoHumanCount();info.ReplyToCommand($"[ZRTools] zr_auto_bots={(autoBotsEnabled?1:0)}; humans={humans}; target_bots={(autoBotsEnabled?AutoBotPopulation.DesiredBots(humans,Config.AutoBotsPopulationCap):0)}; population_cap={Config.AutoBotsPopulationCap}");
 }
 private void SetAutoBots(bool enabled){
  bool wasEnabled=autoBotsEnabled;autoBotsEnabled=enabled;lastAutoHumans=lastAutoTarget=-1;
  if(enabled)ReconcileAutoBots();
  else if(wasEnabled){Server.ExecuteCommand("bot_quota 0");Server.ExecuteCommand("bot_kick");}
  Console.WriteLine($"[ZRTools] Automatic bot population {(enabled?"enabled":"disabled")}.");
 }
 private object AutoBotsMenu(CCSPlayerController admin){
  var menu=api!.CreateMenuWithBack($"Automatic bots: {(autoBotsEnabled?"ON":"OFF")}","zr_tools",admin);
  int humans=AutoHumanCount(),target=AutoBotPopulation.DesiredBots(humans,Config.AutoBotsPopulationCap);
  api.AddMenuOption(menu,$"Humans: {humans}; target bots: {target}; cap: {Config.AutoBotsPopulationCap}",_=>{},true);
  api.AddMenuOption(menu,autoBotsEnabled?"Disable and remove bots":"Enable automatic bots",p=>{if(!CanManage(p))return;SetAutoBots(!autoBotsEnabled);api.OpenMenu(AutoBotsMenu(p),p);});
  return menu;
 }
 private void ReconcileAutoBots(){
  if(!autoBotsEnabled||!ready||spawningBot)return;
  int humans=AutoHumanCount(),target=AutoBotPopulation.DesiredBots(humans,Config.AutoBotsPopulationCap);
  var quota=ConVar<int>.Find("bot_quota");if(quota==null)return;
  if(ConVar<string>.Find("bot_quota_mode") is {} mode&&mode.Value!="normal")mode.Value="normal";
  if(ConVar<string>.Find("bot_join_team") is {} join&&join.Value!="T")join.Value="T";
  if(quota.Value!=target)quota.Value=target;
  if(humans!=lastAutoHumans||target!=lastAutoTarget){
   Console.WriteLine($"[ZRTools] AUTO BOTS humans={humans}; target={target}; actual={Utilities.GetPlayers().Count(p=>p.IsBot)}; cap={Config.AutoBotsPopulationCap}");
   lastAutoHumans=humans;lastAutoTarget=target;
  }
 }
 private void StopAutoBots(){autoBotTimer?.Kill();if(autoBotsEnabled&&ConVar<int>.Find("bot_quota") is {} quota)quota.Value=0;autoBotsEnabled=false;autoBotsRegistered=false;}
}
