using CounterStrikeSharp.API.Core;
using Nvm.Routes;
namespace Nvm.ZRTools;
public sealed partial class ZRTools {
 private void ChangeJumpPoint(CCSPlayerController p,SavedRouteDraft draft,int point){
  string before=EditorSnapshot(draft);var saved=draft.Points[point];
  draft.Points[point]=saved with{Movement=RouteJump.Toggle(saved.Movement),LadderYaw=null,Attack=null};CommitEditor(draft);
  string after=EditorSnapshot(draft);
  foreach(var cursor in routeInsertions.Values.Where(c=>c.Expected==before)){cursor.Expected=after;cursor.History.Clear();}
  p.PrintToChat(ChatText.Prefix+$"Point #{point+1}: {draft.Points[point].Movement.ToUpperInvariant()}."+(draft.Points[point].Movement=="jump"?" Place this before the obstacle; the next point is the landing direction.":draft.Points[point].Movement=="slow"?" Hold walk from the incoming midpoint to the outgoing midpoint.":draft.Points[point].Movement=="wait"?" Stand still here until the next point is nearby and the exit is clear.":draft.Points[point].Movement=="lock"?" Ignore visible humans on the way here and through the next point.":draft.Points[point].Movement=="ride"?" Hold still on a platform until the next point is safe to reach.":draft.Points[point].Movement=="stack"?" Wait together for 20 seconds from first arrival, then resume normally.":draft.Points[point].Movement=="crouch"?" Crouch through this point and its continuation.":""));
 }
 private void ToggleAimedJumpPoint(CCSPlayerController p)=>EditSafe(p,()=>{
  var draft=ReadEditor();int point=AimedSavedRoutePoint(p,draft);
  if(point<0)throw new InvalidOperationException("Aim at an existing route point marker.");
  ChangeJumpPoint(p,draft,point);
 });
}
