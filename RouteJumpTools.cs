using CounterStrikeSharp.API.Core;
using Nvm.Routes;
using CounterStrikeSharp.API.Modules.Utils;
namespace Nvm.ZRTools;
public sealed partial class ZRTools {
 // Route actions are per-editor intents, never movement types in the saved graph.
 private sealed record PointCycle(int Point,string State,SavedRoutePoint Original,string Expected);
 private readonly Dictionary<ulong,PointCycle> pointCycles=new();
 private void ResetCycle(ulong id){if(pointCycles.Remove(id))routeMarkersDirty=true;}
 private void ChangeJumpPoint(CCSPlayerController p,SavedRouteDraft draft,int point){
  string before=EditorSnapshot(draft);var saved=draft.Points[point];
  if(detachedStarts.TryGetValue(KeyOf(saved),out var detached)){RestoreStart(p,draft,point,detached);return;}
  var cycle=pointCycles.GetValueOrDefault(p.SteamID);
  if(cycle?.Point!=point||cycle.Expected!=before)cycle=new(point,saved.Movement,saved,before);
  AttackPlacement? pick=null;
  if(cycle.State=="jump"){
   var view=GetRouteAimView(p);
   var hit=Trace.TraceShape(view.Eye,view.Angles,view.Pawn,placementCollision);
   var raw=hit.HitEntity();
   if(hit.DidHit()&&!hit.IsAllSolid&&raw.IsValid&&RouteAttack.AutoDetect(raw.DesignerName,raw.As<CBaseEntity>().TakesDamage)){
    try{pick=PickAttackPoint(view);}
    catch(InvalidOperationException e){p.PrintToChat(ChatText.AdminPrefix+"ATTACK unavailable. "+e.Message);}
   }
  }
  string next=RouteJump.EditorNext(cycle.State,pick!=null),label=RouteJump.ActionLabel(next);
  draft.Points[point]=pick!=null?saved with{X=pick.Stand.X,Y=pick.Stand.Y,Z=pick.Stand.Z,Movement="attack",LadderYaw=null,Attack=pick.Target}:
   next=="branch"?cycle.Original:cycle.Original with{Movement=RouteJump.SavedMovement(next,cycle.Original.Movement),LadderYaw=null,Attack=null};
  if(next=="new"){DetachStart(p,draft,point);return;}
  if(draft.Points[point]!=saved)CommitEditor(draft);
  string after=EditorSnapshot(draft);
  foreach(var cursor in routeInsertions.Values.Where(c=>c.Expected==before)){cursor.Expected=after;cursor.History.Clear();}
  pointCycles[p.SteamID]=cycle with{State=next,Expected=after};routeMarkersDirty=true;
  if(label.Length>0){
   p.PrintToChat(ChatText.AdminPrefix+$"#{point+1} {label}. "+"Place a point to branch from here."+" Click here again to cycle.");
   return;
  }
  p.PrintToChat(ChatText.AdminPrefix+$"Point #{point+1}: {draft.Points[point].Movement.ToUpperInvariant()}."+(next=="try"?" Place the next waypoint to branch here. Bots return after 6s stalled. Click here again to cycle.":draft.Points[point].Movement=="jump"?" Place this before the obstacle; the next point is the landing direction.":draft.Points[point].Movement=="slow"?" Hold walk from the incoming midpoint to the outgoing midpoint.":draft.Points[point].Movement=="wait"?" Stand still here until the next point is nearby and the exit is clear.":draft.Points[point].Movement=="lock"?" Ignore visible humans on the way here and through the next point.":draft.Points[point].Movement=="ride"?" Hold still on a platform until the next point is safe to reach.":draft.Points[point].Movement=="stack"?" Wait together for 20 seconds from first arrival, then resume normally.":draft.Points[point].Movement=="crouch"?" Crouch through this point and its continuation.":""));
 }
 private void ToggleAimedJumpPoint(CCSPlayerController p)=>EditSafe(p,()=>{
  var draft=ReadEditor();int point=AimedSavedRoutePoint(p,draft);
  if(point<0)throw new InvalidOperationException("Aim at an existing route point marker.");
  ChangeJumpPoint(p,draft,point);
 });
}
