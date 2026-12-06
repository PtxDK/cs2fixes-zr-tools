using CounterStrikeSharp.API;
using CounterStrikeSharp.API.Core;
using CounterStrikeSharp.API.Modules.Cvars;
using CounterStrikeSharp.API.Modules.Memory.DynamicFunctions;
using CounterStrikeSharp.API.Modules.Utils;
namespace Nvm.ZRTools;
public sealed partial class ZRTools {
 private bool spawningBot;
 private bool awaitingInitialInfection;
 private PinnedFunction? botSpawn;
 private object SpawnBotMenu(CCSPlayerController admin) {
  var menu=api!.CreateMenuWithBack("Spawn zombie bot","zr_tools",admin);
  api.AddMenuOption(menu,"Spawn at my crosshair",SpawnBot,spawningBot);
  return menu;
 }
 private object KickBotMenu(CCSPlayerController admin) {
  var menu=api!.CreateMenuWithBack("Kick bots","zr_tools",admin);
  if(!CanManage(admin))return menu;
  var bots=Utilities.GetPlayers().Where(p=>p.IsBot).ToArray();
  if(bots.Length==0)api.AddMenuOption(menu,"No bots on server",_=>{},true);
  foreach(var bot in bots)api.AddMenuOption(menu,bot.PlayerName,p=>{
   if(!CanManage(p)||!bot.IsValid||!bot.IsBot||bot.UserId is not int id)return;
   Server.ExecuteCommand($"kickid {id}");Server.ExecuteCommand($"bot_quota {Math.Max(0,Utilities.GetPlayers().Count(b=>b.IsBot)-1)}");
   p.PrintToChat($"{ChatText.Prefix}Kicked bot {ChatText.Player(bot.PlayerName)}.");
  });
  if(bots.Length>0)api.AddMenuOption(menu,"Kick all bots",p=>{if(!CanManage(p))return;if(autoBotsEnabled)SetAutoBots(false);Server.ExecuteCommand("bot_kick");Server.ExecuteCommand("bot_quota 0");p.PrintToChat(ChatText.Prefix+"All bots kicked.");});
  return menu;
 }
 private void SpawnBot(CCSPlayerController admin) {
  if(!CanManage(admin)||spawningBot)return;
  if(autoBotsEnabled){admin.PrintToChat(ChatText.Error("Disable automatic bots before spawning a manual test bot."));return;}
  var pawn=admin.PlayerPawn.Value;
  if(pawn is not {IsValid:true,LifeState:0}||pawn.AbsOrigin==null){admin.PrintToChat(ChatText.Error("Join a team and spawn first."));return;}
  var eye=new Vector(pawn.AbsOrigin.X,pawn.AbsOrigin.Y,pawn.AbsOrigin.Z+pawn.ViewOffset.Z);
  var hit=Trace.TraceShape(eye,pawn.EyeAngles,pawn);
  if(!hit.DidHit()||hit.IsAllSolid||hit.Normal.Z<0.5f){admin.PrintToChat(ChatText.Error("Aim at a walkable floor surface."));return;}
  var end=hit.EndPos;var destination=new Vector(end.X,end.Y,end.Z+2);
  var hull=Trace.TraceHullShape(destination,destination,new Vector(-16,-16,0),new Vector(16,16,72),pawn);
  if(hull.IsAllSolid){admin.PrintToChat(ChatText.Error("There is not enough room for a bot there."));return;}
  string map=Server.MapName;float yaw=pawn.EyeAngles.Y;var existing=Utilities.GetPlayers().Where(p=>p.IsBot).Select(p=>p.Handle).ToHashSet();
  // Increase the desired population once; bot_add_t can also raise quota and create an extra bot.
  spawningBot=true;Server.ExecuteCommand("bot_quota_mode normal");Server.ExecuteCommand("bot_join_team T");Server.ExecuteCommand($"bot_quota {existing.Count+1}");
  int attempts=0;
  CounterStrikeSharp.API.Modules.Timers.Timer? timer=null;
  timer=AddTimer(.1f,()=>{
   if(!ready||Server.MapName!=map){spawningBot=false;timer?.Kill();return;}
   var bot=Utilities.GetPlayers().FirstOrDefault(p=>p.IsBot&&!existing.Contains(p.Handle));
   if(bot?.PlayerPawn.Value is {IsValid:true,LifeState:0} bp) {
    if(!awaitingInitialInfection)debugWinGuard.Run(()=>infect!.Invoke(bot.Handle,bot.Handle,true));
    bp.Teleport(destination,new QAngle(0,yaw,0),new Vector(0,0,0));spawningBot=false;timer?.Kill();
    if(admin.IsValid)admin.PrintToChat($"{ChatText.Prefix}Spawned bot {ChatText.Player(bot.PlayerName)} at your crosshair{(awaitingInitialInfection?" (waiting for first infection)":" (zombie)")}.");
    Console.WriteLine($"[ZRTools] Admin {admin.SteamID} spawned bot {bot.PlayerName} at {destination.X},{destination.Y},{destination.Z} on {map}.");
   } else if(++attempts>=50){spawningBot=false;timer?.Kill();if(admin.IsValid)admin.PrintToChat(ChatText.Error("Bot could not spawn: check server capacity and bot settings."));}
  },CounterStrikeSharp.API.Modules.Timers.TimerFlags.REPEAT|CounterStrikeSharp.API.Modules.Timers.TimerFlags.STOP_ON_MAPCHANGE);
 }
 private HookResult PreventBotCure(DynamicHook hook)=>ZombieBotSpawn(hook);
 private HookResult ZombieBotSpawn(DynamicHook hook) {
  var p=Controller(hook.GetParam<nint>(0));if(p==null||!p.IsBot||awaitingInitialInfection)return HookResult.Continue;
  debugWinGuard.Run(()=>infect!.Invoke(p.Handle,p.Handle,true));
  return HookResult.Handled;
 }
}
