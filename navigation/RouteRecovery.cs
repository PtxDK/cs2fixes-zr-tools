using CounterStrikeSharp.API;
using CounterStrikeSharp.API.Core;
namespace BotNav;
public partial class BotNavPlugin {
 private void CheckRouteRecovery(AutomaticRoute route,CCSPlayerPawn pawn,float now,bool pursuing){
  if(pawn.Bot==null||pawn.AbsOrigin==null)return;
  if(pursuing){route.LastApproach=now;route.NoPathSince=-1;return;}
  if(route.RecoveryRetryAfter>0){if(now<route.RecoveryRetryAfter)return;route.Cursor.ResetAttempts();route.RecoveryRetryAfter=0;}
  var o=pawn.AbsOrigin;var goal=route.Points[route.Cursor.TargetIndex];
  float distance=(float)Math.Sqrt(Math.Pow(o.X-goal.X,2)+Math.Pow(o.Y-goal.Y,2)+4*Math.Pow(o.Z-goal.Z,2));
  if(distance<route.BestDistance-Config.ProgressDistance){route.BestDistance=distance;route.LastApproach=now;}
  bool hasPath=TryReadPathSnapshot(pawn.Bot,out var path,out _)&&path.Nodes.Length>0;
  if(hasPath)route.NoPathSince=-1;else if(route.NoPathSince<0)route.NoPathSince=now;
  bool noPath=route.NoPathSince>=0&&now-route.NoPathSince>=Config.RouteNoPathSeconds;
  bool stalled=now-route.LastApproach>=Config.RouteNoProgressSeconds;
  if(!noPath&&!stalled)return;
  if(route.Cursor.TryBacktrack(o.X,o.Y,o.Z,Config.RouteBacktrackPoints,Config.RouteRejoinRadius,Config.WaypointHeightTolerance,out int anchor)){
   Console.WriteLine($"[ZRNavigation] AUTO BACKTRACK bot={route.Bot.PlayerName}; anchor={anchor+1}; forward_point={route.Stage+1}; no_path={noPath}; stalled={stalled}; position={o}");
   route.LastIssue=-100;route.BestDistance=float.PositiveInfinity;route.LastApproach=now;route.NoPathSince=-1;
  }else{
   route.RecoveryRetryAfter=now+Config.RouteRecoveryRetrySeconds;route.LastIssue=-100;
   Console.WriteLine($"[ZRNavigation] AUTO BACKTRACK EXHAUSTED bot={route.Bot.PlayerName}; retry_seconds={Config.RouteRecoveryRetrySeconds}; no teleport or kick");
  }
 }
}
