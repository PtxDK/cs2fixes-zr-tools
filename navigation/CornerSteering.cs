using CounterStrikeSharp.API;
using CounterStrikeSharp.API.Core;
using CounterStrikeSharp.API.Modules.Utils;
namespace BotNav;
public partial class BotNavPlugin {
 private sealed record CornerInput(CCSPlayerController Bot,Vector Goal,float Sampled,float StopRadius=12);
 private readonly Dictionary<nint,CornerInput> cornerInputs=new();
 private readonly Dictionary<nint,string> cornerNotes=new();
 private bool TrySupportedApproach(CCSPlayerPawn pawn,Vector origin,Vector goal,float now,CCSPlayerController bot,bool terminal){
  float dx=goal.X-origin.X,dy=goal.Y-origin.Y,distance=MathF.Sqrt(dx*dx+dy*dy);
  if(distance>(terminal?640:420)||Math.Abs(goal.Z-origin.Z)>22||(pawn.Flags&1)==0)return false;
  // A finished bot can still drift under native navigation. Hold locally until pursuit starts.
  if(terminal&&distance<=56){
   cornerNotes[pawn.Handle]="holding route endpoint";
   cornerInputs[pawn.Handle]=new(bot,goal,now,56);
   return true;
  }
  if(distance<12)return false;
  // Called by the route update, never by the per-tick input writer.
  bool Dynamic(Vector at){
   var tr=Trace.TraceHullShape(new Vector(at.X,at.Y,at.Z+12),new Vector(at.X,at.Y,at.Z-16),new Vector(-6,-6,0),new Vector(6,6,2),pawn,ladderGeometry);
   if(!tr.DidHit()||tr.IsAllSolid||tr.Normal.Z<.65f)return false;
   var e=tr.HitEntity();
   return e.IsValid&&e.DesignerName is "func_physbox" or "func_breakable" or "func_brush" or "func_movelinear" or "func_door";
  }
  if(!terminal&&!Dynamic(goal)&&!Dynamic(origin))return false;
  var body=Trace.TraceHullShape(new Vector(origin.X,origin.Y,origin.Z+18),new Vector(goal.X,goal.Y,goal.Z+18),new Vector(-16,-16,0),new Vector(16,16,54),pawn,ladderGeometry);
  if(body.DidHit()||body.IsAllSolid)return false;
  // Check the actual deck each update. A removed segment must invalidate steering immediately.
  int steps=(int)MathF.Ceiling(distance/32);float floor=origin.Z;
  for(int i=1;i<=steps;i++){
   float f=(float)i/steps,x=origin.X+f*dx,y=origin.Y+f*dy;
   var tr=Trace.TraceHullShape(new Vector(x,y,floor+18),new Vector(x,y,floor-18),new Vector(-8,-8,0),new Vector(8,8,2),pawn,ladderGeometry);
   if(!tr.DidHit()||tr.IsAllSolid||tr.Normal.Z<.65f)return false;
   floor=tr.EndPos.Z;
  }
  if(Math.Abs(floor-goal.Z)>18)return false;
  cornerNotes[pawn.Handle]=terminal?"returning to route endpoint":"supported dynamic floor";
  cornerInputs[pawn.Handle]=new(bot,goal,now,terminal?56:12);
  return true;
 }
 private void UpdateCornerSteering(AutomaticRoute route,CCSPlayerPawn pawn,float now){
  bool continuing=cornerInputs.TryGetValue(pawn.Handle,out var previous)&&now-previous.Sampled<=.6f&&ReferenceEquals(previous.Goal,route.Points[route.Cursor.TargetIndex]);
  cornerInputs.Remove(pawn.Handle);cornerNotes[pawn.Handle]="not eligible for a short visible walk approach";
  if(route.Pursuing||route.LadderActive||route.Traversal[route.Cursor.TargetIndex].Movement!="walk"||pawn.MoveType!=MoveType_t.MOVETYPE_WALK||pawn.AbsOrigin is not {} o||breakableInputs.ContainsKey(pawn.Handle)||crouchInputs.ContainsKey(pawn.Handle)||swimmingInputs.ContainsKey(pawn.Handle)||jumpSequences.ContainsKey(pawn.Handle))return;
  // Keep the approach on the recorded line instead of cutting across the bridge bends.
  var waypoint=route.Points[route.Cursor.TargetIndex];
  bool terminal=route.Finished||route.Graph.Next[route.Cursor.TargetIndex].Length==0;
  if(TrySupportedApproach(pawn,o,waypoint,now,route.Bot,terminal)||route.Finished)return;
  if(route.Moria&&o.Y>-3600&&o.Z> -90&&waypoint.Y>-3600&&Math.Abs(waypoint.Z-o.Z)<65&&
     Math.Pow(waypoint.X-o.X,2)+Math.Pow(waypoint.Y-o.Y,2)<560*560&&
     ((pawn.Flags&1)!=0||continuing)&&now-route.LastProgress<4){
   // Lower bridge: the two saved markers straddle a bend. Follow the
   // inside of the deck while crossing it, then return to the saved goal.
   if(MoriaBridge.Bend(o.X,o.Y,o.Z,waypoint.X,waypoint.Y,waypoint.Z) is {} bend)
    waypoint=new Vector(bend.X,bend.Y,bend.Z);
   // Look just beyond the next navigation sample. A far slope must not
   // invalidate the clear stretch immediately in front of the bot.
   float wx=waypoint.X-o.X,wy=waypoint.Y-o.Y;
   float part=o.Z<0?Math.Min(1,100/Math.Max(1,MathF.Sqrt(wx*wx+wy*wy))):1;
   var clear=Trace.TraceHullShape(new Vector(o.X,o.Y,o.Z+20),new Vector(o.X+wx*part,o.Y+wy*part,o.Z+20+(waypoint.Z-o.Z)*part),new Vector(-12,-12,0),new Vector(12,12,48),pawn,ladderGeometry);
   if(!clear.IsAllSolid&&!clear.DidHit()){
    if(o.Z<0){
     var deck=Trace.TraceHullShape(new Vector(o.X+wx*part,o.Y+wy*part,o.Z+32),new Vector(o.X+wx*part,o.Y+wy*part,o.Z-48),new Vector(-8,-8,0),new Vector(8,8,2),pawn,ladderGeometry);
     if(!deck.DidHit()||deck.IsAllSolid||deck.Normal.Z<.5f)return;
    }
    cornerInputs[pawn.Handle]=new(route.Bot,waypoint,now);return;
   }
  }
  bool stalled=route.DirectApproach.Observe(now,route.Cursor.TargetIndex,o.X,o.Y,o.Z);
  if(!route.Graph.TightCorners[route.Cursor.TargetIndex]&&!stalled&&!continuing){cornerNotes[pawn.Handle]="native navigation first: waiting for two seconds within a 24-unit area";return;}
  var goal=route.Points[route.Cursor.TargetIndex];float dx=goal.X-o.X,dy=goal.Y-o.Y,distance=MathF.Sqrt(dx*dx+dy*dy);
  if(distance<8||distance>256||Math.Abs(goal.Z-o.Z)>24){cornerNotes[pawn.Handle]=$"distance/height: distance={distance:F1}; delta_z={goal.Z-o.Z:F1}";return;}
  var sight=Trace.TraceEndShape(new Vector(o.X,o.Y,o.Z+pawn.ViewOffset.Z),new Vector(goal.X,goal.Y,goal.Z+36),pawn,jumpCollision);
  if(sight.DidHit()||sight.IsAllSolid){cornerNotes[pawn.Handle]="target is not directly visible";return;}
  // Ignore only the walkable step-height at the feet; the upper body must have a clear corridor.
  var body=Trace.TraceHullShape(new Vector(o.X,o.Y,o.Z+18),new Vector(goal.X,goal.Y,goal.Z+18),new Vector(-16,-16,0),new Vector(16,16,54),pawn,jumpCollision);
  if(body.DidHit()||body.IsAllSolid){var e=body.HitEntity();cornerNotes[pawn.Handle]=$"body blocked: entity={(e.IsValid?e.DesignerName:"world/none")}; hit={body.EndPos}; solid={body.IsAllSolid}";return;}
  int samples=Math.Max(1,(int)MathF.Ceiling(distance/32));float floor=o.Z;
  for(int i=1;i<=samples;i++){
   float f=(float)i/samples,x=o.X+dx*f,y=o.Y+dy*f;
   // A foot-sized support hull bridges tiny seams just as a player's collision hull does.
   var support=Trace.TraceHullShape(new Vector(x,y,floor+18),new Vector(x,y,floor-18),new Vector(-16,-16,0),new Vector(16,16,2),pawn,jumpCollision);
   var entity=support.HitEntity();if(!support.DidHit()||support.IsAllSolid||support.Normal.Z<.65f||Math.Abs(support.EndPos.Z-floor)>18||entity.IsValid&&entity.DesignerName=="player"){cornerNotes[pawn.Handle]=$"support blocked: sample={i}/{samples}; xy={x:F1},{y:F1}; hit={support.DidHit()}; solid={support.IsAllSolid}; normal={support.Normal.Z:F2}; floor={floor:F1}; end={support.EndPos}; entity={(entity.IsValid?entity.DesignerName:"world/none")}";return;}
   floor=support.EndPos.Z;
  }
  if(Math.Abs(floor-goal.Z)>18){cornerNotes[pawn.Handle]=$"endpoint floor mismatch: {floor:F1} vs goal {goal.Z:F1}";return;}
  cornerNotes[pawn.Handle]="validated visible point, body clearance and floor support";
  cornerInputs[pawn.Handle]=new(route.Bot,goal,now);
 }
 private void RegisterCornerSteering(){
  AddCommand("css_zr_corner_status","Server console: inspect corner corridor support and target",(p,c)=>{if(p!=null)return;foreach(var route in automaticRoutes.Values)if(route.Bot.IsValid&&route.Bot.PlayerPawn.Value is {IsValid:true} pawn)c.ReplyToCommand($"[ZRNavigation] corner_bot={route.Bot.PlayerName}; point={route.Cursor.TargetIndex+1}; tight={route.Graph.TightCorners[route.Cursor.TargetIndex]}; position={pawn.AbsOrigin}; goal={route.Points[route.Cursor.TargetIndex]}; note={cornerNotes.GetValueOrDefault(pawn.Handle,"not sampled")}");});
  RegisterListener<Listeners.OnMapEnd>(()=>{cornerInputs.Clear();cornerNotes.Clear();});
  RegisterEventHandler<EventRoundStart>((e,i)=>{cornerInputs.Clear();cornerNotes.Clear();return HookResult.Continue;});
  RegisterListener<Listeners.OnTick>(()=>{
   DriveHills();
   foreach(var pair in cornerInputs.ToArray()){
    var input=pair.Value;if(!input.Bot.IsValid||input.Bot.PlayerPawn.Value is not {IsValid:true,LifeState:0} pawn||pawn.Handle!=pair.Key||Server.CurrentTime-input.Sampled>.6f||automaticMapEnding||routeRunning){cornerInputs.Remove(pair.Key);continue;}
    if(pawn.Bot is not {} bot||pawn.MovementServices is not {} move||pawn.AbsOrigin is not {} o||jumpSequences.ContainsKey(pawn.Handle)||breakableInputs.ContainsKey(pawn.Handle))continue;
    float dx=input.Goal.X-o.X,dy=input.Goal.Y-o.Y;
    if(dx*dx+dy*dy<=input.StopRadius*input.StopRadius){bot.ForwardSpeed=bot.LeftSpeed=0;move.CmdForwardMove=move.CmdLeftMove=0;bot.ButtonFlags&=~MoveMask;move.QueuedButtonDownMask&=~MoveMask;move.QueuedButtonChangeMask|=MoveMask;continue;}
    float yaw=MathF.Atan2(dy,dx)*180/MathF.PI;
    bot.LookYaw=yaw;bot.LookPitch=0;bot.InhibitLookAroundTimestamp=Server.CurrentTime+1;bot.LookAtSpot.X=input.Goal.X;bot.LookAtSpot.Y=input.Goal.Y;bot.LookAtSpot.Z=o.Z+pawn.ViewOffset.Z;bot.LookAtSpotTimestamp=Server.CurrentTime;bot.LookAtSpotDuration=.4f;
    pawn.EyeAngles.Y=yaw;pawn.V_angle.Y=yaw;bot.IsRunning=true;bot.ForwardSpeed=Config.ForwardSpeed;bot.LeftSpeed=0;move.CmdForwardMove=1;move.CmdLeftMove=0;
    bot.ButtonFlags=(bot.ButtonFlags&~MoveMask)|8;move.QueuedButtonDownMask=(move.QueuedButtonDownMask&~MoveMask)|8;move.QueuedButtonChangeMask|=MoveMask;
   }
  });
 }
}
