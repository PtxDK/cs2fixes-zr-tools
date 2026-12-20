using CounterStrikeSharp.API;
using CounterStrikeSharp.API.Core;
using Nvm.Routes;
namespace BotNav;
public partial class BotNavPlugin {
 private bool UpdatePositionJump(AutomaticRoute route,CCSPlayerPawn pawn,float now){
  var o=pawn.AbsOrigin!;
  if(route.PositionWatch.Observe(now,o.X,o.Y,o.Z)){
   if(jumpSequences.Remove(pawn.Handle,out var jump))ClearJumpSequence(pawn,jump);
   ClearCrouch(pawn);cornerInputs.Remove(pawn.Handle);RemoveBreakable(pawn);RemoveSwimming(pawn);attackPointRuns.Remove(pawn.Handle);recoveryMemory.Remove(pawn.Handle);
   if(guidedLadders.Remove(pawn.Handle))ClearLadderInput(pawn);
   route.LadderActive=route.LadderAttached=route.LadderExiting=route.LadderExitJumped=false;route.LadderRetryAfter=0;route.RecoveryWaiting=false;route.CrawlAlignmentGoal=null;route.DropColumn=null;route.FailedApproachGoal=null;
   route.WaitingAtPoint=false;route.WaitNode=-1;route.SlowWalking=false;route.Pursuing=false;route.HasEnemyPosition=false;route.LastVisible=-100;
   route.JumpReanchorGraph=ReadAutomaticPoints()??route.Graph;route.JumpReanchorPending=true;Release(route.Bot.Slot);
   Console.WriteLine($"[ZRNavigation] POSITION JUMP bot={route.Bot.PlayerName}; old_target={route.Cursor.TargetIndex+1}; position={o}; traversal_success=False");
  }
  if(!route.JumpReanchorPending)return false;
  var graph=route.JumpReanchorGraph??route.Graph;int nearest=TraversalRecovery.NearbyAfterJump(graph,o.X,o.Y,o.Z);
  if(nearest<0)return true; // Wait for a nearby supported route height instead of resuming a distant stale target.
  if(route.Graph!=graph)route.Inclined=RouteTerrain.InclinedClimbs(graph);route.Graph=graph;route.Traversal=graph.Points;route.Points=graph.Points.Select(p=>new CounterStrikeSharp.API.Modules.Utils.Vector(p.X,p.Y,p.Z)).ToArray();route.Cursor=new GraphCursor(graph,nearest);
  route.JumpReanchorPending=false;route.JumpReanchorGraph=null;route.LastIssue=-100;route.LastProgress=now;route.GroundTarget=-1;route.GroundRejoinAfter=now+2;
  Console.WriteLine($"[ZRNavigation] POSITION REANCHOR bot={route.Bot.PlayerName}; point={nearest+1}; position={o}; reason=external-position-jump; traversal_success=False");return false;
 }
}
