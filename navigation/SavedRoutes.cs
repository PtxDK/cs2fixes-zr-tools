using CounterStrikeSharp.API;
using CounterStrikeSharp.API.Core;
using CounterStrikeSharp.API.Modules.Utils;
using CounterStrikeSharp.API.Modules.Cvars;
using CounterStrikeSharp.API.Modules.Timers;
namespace BotNav;
public partial class BotNavPlugin {
 private void RegisterSavedRoute() {
  AddCommand("css_zrnavroute","Test the saved route for the current map",(caller,info)=>{
   if(caller!=null&&!CounterStrikeSharp.API.Modules.Admin.AdminManager.PlayerHasPermissions(caller,Config.AdminPermission))return;
   if(routeRunning){info.ReplyToCommand("Route already running; !zrnavstop cancels it.");return;}
   if(!_moveToReady||!NavMem.Ready){info.ReplyToCommand("Native navigation is unavailable; check the server log.");return;}
   if(Utilities.GetPlayers().Any(p=>p.IsBot)){info.ReplyToCommand("Remove existing bots before starting the route run.");return;}
   Vector[] points;bool[] locks; float acceptanceRadius=Config.WaypointRadius,verticalTolerance=Config.WaypointHeightTolerance,pursuitGrace=Config.PursuitGraceSeconds;
   try {
    string file=Path.GetFullPath(Path.Combine(ModuleDirectory,"../../configs/plugins/ZRTools/routes",Server.MapName+".draft.json"));
    using var doc=System.Text.Json.JsonDocument.Parse(File.ReadAllText(file));
    if(doc.RootElement.GetProperty("map").GetString()!=Server.MapName)throw new Exception("Draft map mismatch");
    locks=doc.RootElement.GetProperty("points").EnumerateArray().Select(p=>p.TryGetProperty("movement",out var m)&&m.GetString()=="lock").ToArray();
    points=doc.RootElement.GetProperty("points").EnumerateArray().Select(p=>new Vector(p.GetProperty("x").GetSingle(),p.GetProperty("y").GetSingle(),p.GetProperty("z").GetSingle())).ToArray();
    if(points.Length<2||points.Length>4096||points.Any(p=>!float.IsFinite(p.X)||!float.IsFinite(p.Y)||!float.IsFinite(p.Z)))throw new Exception("Invalid point count or coordinates");
   }catch(Exception e){info.ReplyToCommand("Could not load route: "+e.Message);return;}
   savedMode=ConVar<string>.Find("bot_quota_mode")!.Value;savedJoin=ConVar<string>.Find("bot_join_team")!.Value;
   routeRunning=true;int run=++routeRun,attempts=0,ticks=0,stage=1,legStarted=0,lastVisibleTick=-1000; bool wasPursuing=false;
   var start=points[0];
   Server.PrintToChatAll($" \u0004[Zombie:Reborn]\u0001 [Bots] Saved route: {points.Length} points. Zombie starts at point 1, then runs points 2-{points.Length}. !zrnavstop cancels.");
   Server.ExecuteCommand("bot_quota_mode normal");Server.ExecuteCommand("bot_join_team T");Server.ExecuteCommand("bot_quota 1");
   spawnTimer=AddTimer(.1f,()=>{
    if(!routeRunning||routeRun!=run)return;
    var bots=Utilities.GetPlayers().Where(p=>p.IsBot).ToArray();
    if(bots.Length>1){Console.WriteLine("[ZRNavigation] ABORT extra bot");EndRoute();return;}
    var bot=bots.FirstOrDefault();
    if(bot?.PlayerPawn.Value is not {IsValid:true,LifeState:0} pawn){if(++attempts>100)EndRoute();return;}
    if(bot.TeamNum!=2||pawn.Bot==null){EndRoute();return;}
    routeBot=bot;spawnTimer?.Kill();spawnTimer=null;ResetJumpRecovery();
    pawn.Teleport(start,new QAngle(0,0,0),new Vector(0,0,0));Release(bot.Slot);
    InvokeMoveTo(pawn.Bot,points[stage].X,points[stage].Y,points[stage].Z,RouteType.Fastest);
    Console.WriteLine($"[ZRNavigation] BEGIN bot={bot.PlayerName}; start={start}; points={points.Length}; target_point={stage+1}; radius={acceptanceRadius}; vertical={verticalTolerance}; pursuit_grace={pursuitGrace}");
    sampleTimer=AddTimer(.1f,()=>{
     if(!routeRunning||routeRun!=run)return;
     if(!bot.IsValid||bot.TeamNum!=2||bot.PlayerPawn.Value is not {IsValid:true,LifeState:0} bp||bp.Bot==null){Console.WriteLine("[ZRNavigation] ABORT bot state/count changed");EndRoute();return;}
     ticks++;var o=bp.AbsOrigin!;var target=points[stage];
     double xy=Math.Sqrt(Math.Pow(o.X-target.X,2)+Math.Pow(o.Y-target.Y,2));
     var enemy=bp.Bot.Enemy.Value;
     bool visibleHuman=AppDomain.CurrentDomain.GetData("Nvm.ZRTools.CTActor") is not nint&&bp.Bot.IsEnemyVisible&&enemy is {IsValid:true,LifeState:0}&&enemy.TeamNum==3;
     if(locks[stage]||stage>0&&locks[stage-1]){visibleHuman=false;lastVisibleTick=-1000;}
     if(visibleHuman)lastVisibleTick=ticks;
     bool pursuing=visibleHuman||ticks-lastVisibleTick<=(int)(pursuitGrace*10);
     bool lostPursuit=wasPursuing&&!pursuing;
     if(wasPursuing!=pursuing)Console.WriteLine($"[ZRNavigation] PURSUIT active={pursuing}; visible={visibleHuman}; point={stage+1}; second={ticks/10.0:F1}");
     wasPursuing=pursuing;
     if(pursuing)legStarted=ticks;
     // Jump recovery runs independently for every zombie bot.
     int reached=-1;
     for(int candidate=stage;candidate<points.Length;candidate++){
      var point=points[candidate];double near=Math.Sqrt(Math.Pow(o.X-point.X,2)+Math.Pow(o.Y-point.Y,2));
      if(near<=acceptanceRadius&&Math.Abs(o.Z-point.Z)<=verticalTolerance)reached=candidate;
     }
     if(reached>=stage){
      if(reached>stage)Console.WriteLine($"[ZRNavigation] SKIP points={stage+1}-{reached}; reached_later_point={reached+1}; pursuing={pursuing}");
      stage=reached;target=points[stage];xy=Math.Sqrt(Math.Pow(o.X-target.X,2)+Math.Pow(o.Y-target.Y,2));
      Console.WriteLine($"[ZRNavigation] ARRIVED point={stage+1}; second={ticks/10.0:F1}; bot={bot.PlayerName}; distance_xy={xy:F1}; radius={acceptanceRadius}; pursuit={pursuing}; position={o}");
      if(stage==points.Length-1){Server.PrintToChatAll(" \u0004[Zombie:Reborn]\u0001 [Bots] Saved route completed.");Console.WriteLine("[ZRNavigation] SUCCESS saved route completed");EndRoute();return;}
      stage++;legStarted=ticks;
      if(!pursuing)InvokeMoveTo(bp.Bot,points[stage].X,points[stage].Y,points[stage].Z,RouteType.Fastest);
      Server.PrintToChatAll($" \u0004[Zombie:Reborn]\u0001 [Bots] {bot.PlayerName}: point {stage}/{points.Length} reached; heading to {stage+1}.");return;
     }
     if(lostPursuit){InvokeMoveTo(bp.Bot,target.X,target.Y,target.Z,RouteType.Fastest);legStarted=ticks;Console.WriteLine($"[ZRNavigation] RESUME point={stage+1}");}
     if(ticks%10==0){
      var task=ReadTaskSummary(bp.Bot);string pathText="no_path";
      if(TryReadPathSnapshot(bp.Bot,out var path,out var error)&&path.Nodes.Length>0){var end=path.Nodes[^1];pathText=$"path={path.Index}/{path.Length}; end={end.Position}";}
      Console.WriteLine($"[ZRNavigation] second={ticks/10.0:F1}; target={stage+1}; bot={bot.PlayerName}; team={bot.TeamNum}; task={task.TaskName}; visible_human={visibleHuman}; pursuing={pursuing}; position={o}; distance_xy={xy:F1}; delta_z={Math.Abs(o.Z-target.Z):F1}; speed={bp.AbsVelocity.Length():F1}; {pathText}");
     }
     if(ticks-legStarted>=Config.WaypointTimeoutSeconds*10||ticks>=Config.RouteTimeoutSeconds*10){Console.WriteLine($"[ZRNavigation] TIMEOUT target={stage+1}");EndRoute();}
    },TimerFlags.REPEAT|TimerFlags.STOP_ON_MAPCHANGE);
   },TimerFlags.REPEAT|TimerFlags.STOP_ON_MAPCHANGE);
  });
 }
}
