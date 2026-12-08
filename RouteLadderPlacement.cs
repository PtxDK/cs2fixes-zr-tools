using CounterStrikeSharp.API.Core;
using CounterStrikeSharp.API.Modules.Utils;
namespace Nvm.ZRTools;
public sealed partial class ZRTools {
 private sealed record LadderPick(Vector Position,float Yaw);
 private LadderPick? TryPickLadderPoint(RouteAimView view){
  var hit=Trace.TraceShape(view.Eye,view.Angles,view.Pawn,placementCollision);
  string entity=TraceEntity(hit);
  bool ladderSurface=(hit.Contents&Contents.Ladder)!=0||entity is "func_ladder" or "func_useableladder";
  if(!LadderPointDetection.IsLadder(hit.DidHit(),hit.IsAllSolid,entity=="player",hit.Normal.Z,ladderSurface))return null;
  return FitLadderPoint(view,hit);
 }
 private LadderPick PickLadderPoint(RouteAimView view){
  var hit=Trace.TraceShape(view.Eye,view.Angles,view.Pawn,placementCollision);
  if(!hit.DidHit()||hit.IsAllSolid||TraceEntity(hit)=="player"||MathF.Abs(hit.Normal.Z)>.5f)throw new InvalidOperationException("Aim at the vertical climbing face in the middle of the ladder.");
  return FitLadderPoint(view,hit);
 }
 private LadderPick FitLadderPoint(RouteAimView view,TraceResult hit){
  float nx=hit.Normal.X,ny=hit.Normal.Y,length=MathF.Sqrt(nx*nx+ny*ny);if(length<.5f)throw new InvalidOperationException("Cannot determine the ladder's facing direction.");
  nx/=length;ny/=length;var end=hit.EndPos;var at=new Vector(end.X+nx*24,end.Y+ny*24,end.Z);
  var hull=Trace.TraceHullShape(at,at,new Vector(-16,-16,0),new Vector(16,16,72),view.Pawn,placementCollision);
  if(hull.IsAllSolid)throw new InvalidOperationException("The ladder point is blocked. Aim at its open climbing face.");
  return new(at,MathF.Atan2(-ny,-nx)*180/MathF.PI);
 }
}
