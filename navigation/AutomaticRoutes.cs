using CounterStrikeSharp.API;
using CounterStrikeSharp.API.Core;
using CounterStrikeSharp.API.Modules.Utils;
using CounterStrikeSharp.API.Modules.Timers;
using System.Text.Json;
namespace BotNav;
public partial class BotNavPlugin {
 private sealed class AutomaticRoute {
  public required CCSPlayerController Bot;
  public required Vector[] Points;
  public int Stage;
  public float LastVisible=-100,LastIssue,LastProgress;
  public bool Pursuing,Finished;
  public float EnemyX,EnemyY,EnemyZ,LastDiagnostic,LastDamage=-100;
  public bool HasEnemyPosition;
 }
 private readonly Dictionary<nint,AutomaticRoute> automaticRoutes=new();
 private CounterStrikeSharp.API.Modules.Timers.Timer? automaticRouteTimer;
 private bool automaticMapEnding;
 private string automaticRouteError="";
 private void RegisterAutomaticRoutes(){
  RegisterListener<Listeners.OnMapStart>(_=>{automaticMapEnding=false;automaticRoutes.Clear();automaticRouteError="";});
  RegisterListener<Listeners.OnMapEnd>(()=>{automaticMapEnding=true;automaticRoutes.Clear();});
  RegisterEventHandler<EventRoundStart>((e,i)=>{automaticRoutes.Clear();automaticRouteError="";return HookResult.Continue;});
  RegisterEventHandler<EventPlayerTeam>((e,i)=>{
   var bot=e.Userid;if(bot is {IsValid:true,IsBot:true}){
    foreach(var key in automaticRoutes.Where(pair=>pair.Value.Bot.Handle==bot.Handle).Select(pair=>pair.Key).ToArray())automaticRoutes.Remove(key);
    Release(bot.Slot);
    Console.WriteLine($"[ZRNavigation] AUTO RESET bot={bot.PlayerName}; new_team={e.Team}; reason=team-change");
   }
   return HookResult.Continue;
  });
  RegisterEventHandler<EventPlayerHurt>((e,i)=>{
   var bot=e.Userid;
   if(bot is {IsValid:true,IsBot:true,TeamNum:2 or 3} && bot.PlayerPawn.Value is {IsValid:true} pawn && automaticRoutes.TryGetValue(pawn.Handle,out var route)){
    route.LastDamage=Server.CurrentTime;
    if(Server.CurrentTime-route.LastDiagnostic>=1){route.LastDiagnostic=Server.CurrentTime;Console.WriteLine($"[ZRNavigation] AUTO HURT bot={bot.PlayerName}; damage={e.DmgHealth}; point={route.Stage+1}; pursuing={route.Pursuing}; position={pawn.AbsOrigin}; task={ReadTaskSummary(pawn.Bot!).TaskName}");}
   }
   return HookResult.Continue;
  });
  automaticRouteTimer=AddTimer(.25f,TickAutomaticRoutes,TimerFlags.REPEAT);
 }
 private Vector[]? ReadAutomaticPoints(){
  try{
   string file=Path.GetFullPath(Path.Combine(ModuleDirectory,"../../configs/plugins/ZRTools/routes",Server.MapName+".draft.json"));
   if(!File.Exists(file))return null;
   using var doc=JsonDocument.Parse(File.ReadAllText(file));
   if(doc.RootElement.GetProperty("map").GetString()!=Server.MapName)throw new Exception("Draft map mismatch");
   var points=doc.RootElement.GetProperty("points").EnumerateArray().Select(p=>new Vector(p.GetProperty("x").GetSingle(),p.GetProperty("y").GetSingle(),p.GetProperty("z").GetSingle())).ToArray();
   if(points.Length<2||points.Length>4096||points.Any(p=>!float.IsFinite(p.X)||!float.IsFinite(p.Y)||!float.IsFinite(p.Z)))throw new Exception("Invalid route points");
   return points;
  }catch(Exception e){if(automaticRouteError!=e.Message){Console.WriteLine("[ZRNavigation] AUTO route unavailable: "+e.Message);automaticRouteError=e.Message;}return null;}
 }
 private void TickAutomaticRoutes(){
  if(automaticMapEnding||!Config.EnableAutomaticSavedRoutes||!_moveToReady||!NavMem.Ready||routeRunning)return;
  var live=new HashSet<nint>();
  foreach(var bot in Utilities.GetPlayers().Where(p=>p.IsBot&&p.TeamNum is 2 or 3)){
   if(bot.PlayerPawn.Value is not {IsValid:true,LifeState:0} pawn||pawn.Bot==null||pawn.AbsOrigin==null)continue;
   live.Add(pawn.Handle);var o=pawn.AbsOrigin;float now=Server.CurrentTime;
   if(!automaticRoutes.TryGetValue(pawn.Handle,out var route)){
    var points=ReadAutomaticPoints();if(points==null)continue;
    int nearest=0;double best=double.MaxValue;
    for(int n=0;n<points.Length;n++){var q=points[n];double d=Math.Pow(o.X-q.X,2)+Math.Pow(o.Y-q.Y,2)+4*Math.Pow(o.Z-q.Z,2);if(d<best){best=d;nearest=n;}}
    route=new(){Bot=bot,Points=points,Stage=nearest,LastProgress=now,LastIssue=-100};automaticRoutes[pawn.Handle]=route;Release(bot.Slot);
    Console.WriteLine($"[ZRNavigation] AUTO BEGIN bot={bot.PlayerName}; point={nearest+1}; points={points.Length}; team={bot.TeamNum}; no_teleport=True");
   }

   var enemy=pawn.Bot.Enemy.Value;
   bool visible=bot.TeamNum==2&&pawn.Bot.IsEnemyVisible&&enemy is {IsValid:true,LifeState:0}&&enemy.TeamNum==3;
   if(visible){route.LastVisible=now;if(enemy!.AbsOrigin is {} eo){route.EnemyX=eo.X;route.EnemyY=eo.Y;route.EnemyZ=eo.Z;route.HasEnemyPosition=true;}}
   bool pursuing=visible||now-route.LastVisible<=Config.PursuitGraceSeconds;
   if(pursuing)route.LastProgress=now;
   bool resume=route.Pursuing&&!pursuing;route.Pursuing=pursuing;
   if(route.Finished){CorrectZombieGoal(route,pawn,now,pursuing);continue;}
   int reached=-1;
   for(int n=route.Stage;n<route.Points.Length;n++){
    var q=route.Points[n];if(Math.Pow(o.X-q.X,2)+Math.Pow(o.Y-q.Y,2)<=Config.WaypointRadius*Config.WaypointRadius&&Math.Abs(o.Z-q.Z)<=Config.WaypointHeightTolerance)reached=n;
   }
   if(reached>=route.Stage){
    Console.WriteLine($"[ZRNavigation] AUTO ARRIVED bot={bot.PlayerName}; point={reached+1}; skipped={reached-route.Stage}; pursuing={pursuing}");
    route.Stage=reached+1;route.LastProgress=now;route.LastIssue=-100;
    if(route.Stage>=route.Points.Length){route.Finished=true;Console.WriteLine($"[ZRNavigation] AUTO COMPLETE bot={bot.PlayerName}; keeping_bot=True");continue;}
   }
   CorrectZombieGoal(route,pawn,now,pursuing);
   // One native goal per leg, plus a refresh after native pursuit or a stalled leg.
   if(!pursuing&&(route.LastIssue<0||resume||now-route.LastProgress>=Config.WaypointTimeoutSeconds)){
    var goal=route.Points[route.Stage];InvokeMoveTo(pawn.Bot,goal.X,goal.Y,goal.Z,RouteType.Fastest);
    route.LastIssue=now;route.LastProgress=now;
    Console.WriteLine($"[ZRNavigation] AUTO MOVE bot={bot.PlayerName}; point={route.Stage+1}; resume={resume}; position={o}; target={goal}");
   }
  }
  foreach(var key in automaticRoutes.Keys.Where(k=>!live.Contains(k)).ToArray())automaticRoutes.Remove(key);
 }
}
