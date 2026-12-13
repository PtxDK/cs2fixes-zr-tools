using CounterStrikeSharp.API;
using CounterStrikeSharp.API.Core;
using CounterStrikeSharp.API.Modules.Utils;
using Nvm.Routes;
namespace BotNav;
public partial class BotNavPlugin {
 private sealed record CrouchInput(CCSPlayerController Bot,Vector? Goal,float Sampled);
 private readonly Dictionary<nint,CrouchInput> crouchInputs=new();
 private void ClearCrouch(CCSPlayerPawn pawn){
  if(!crouchInputs.Remove(pawn.Handle))return;
  if(pawn.Bot is {} bot&&pawn.MovementServices is {} move){bot.IsCrouching=false;bot.ButtonFlags&=~DuckMask;move.QueuedButtonDownMask&=~DuckMask;move.QueuedButtonChangeMask|=DuckMask;}
 }
 private void ClearCrouches(){foreach(var pair in crouchInputs.ToArray())if(pair.Value.Bot.IsValid&&pair.Value.Bot.PlayerPawn.Value is {IsValid:true} pawn&&pawn.Handle==pair.Key)ClearCrouch(pawn);crouchInputs.Clear();}
 private void UpdateCrouchRoute(AutomaticRoute route,CCSPlayerPawn pawn,float now){
  if(pawn.AbsOrigin is not {} o)return;
  // Jump pulses exclusively own duck until landing/timeout.
  if(jumpSequences.ContainsKey(pawn.Handle)){crouchInputs.Remove(pawn.Handle);return;}
  var destination=route.Points[route.Cursor.TargetIndex];
  bool required=RouteCrouch.Required(route.Graph,route.Cursor);
  if(required&&!route.LadderActive&&destination.Z-o.Z>18&&pawn.MoveType==MoveType_t.MOVETYPE_WALK&&(pawn.Flags&33)==1){
   var stand=Trace.TraceHullShape(o,o,new Vector(-16,-16,0),new Vector(16,16,72),pawn,jumpCollision);
   if(!stand.DidHit()&&!stand.IsAllSolid){
    ClearCrouch(pawn);
    if(!RouteJump.RaisedCrouch(destination.Z-o.Z)){
     // A fall can leave the destination above jump height. Recover a connected low approach, never jump straight at the top.
     var queue=new Queue<(int Point,int Depth)>();var seen=new HashSet<int>();queue.Enqueue((route.Cursor.TargetIndex,0));int approach=-1;double best=double.MaxValue;
     while(queue.Count>0){var item=queue.Dequeue();if(!seen.Add(item.Point))continue;
      var point=route.Points[item.Point];double distance=Math.Pow(point.X-o.X,2)+Math.Pow(point.Y-o.Y,2);
      if(item.Depth>0&&route.Cursor.CanRejoin(item.Point)&&Math.Abs(point.Z-o.Z)<=24&&distance<=256*256&&route.Traversal[item.Point].Movement is "walk" or "jump"&&distance<best){approach=item.Point;best=distance;}
      if(item.Depth<GraphCursor.BackwardPointLimit)foreach(int previous in route.Graph.Previous[item.Point])queue.Enqueue((previous,item.Depth+1));
     }
     if(approach>=0&&route.Cursor.RecoverAt(approach)){route.LastIssue=-100;route.LastProgress=now;Console.WriteLine($"[ZRCrouch] RECOVER LOW APPROACH bot={route.Bot.PlayerName}; point={approach+1}; position={o}");}
     return;
    }
    float dx=destination.X-o.X,dy=destination.Y-o.Y;
    if(dx*dx+dy*dy<=96*96&&RouteJump.Direction(dx,dy) is {} direction){
     if(!recoveryMemory.TryGetValue(pawn.Handle,out var memory)){memory=new(){X=o.X,Y=o.Y,Since=now};recoveryMemory[pawn.Handle]=memory;}
     if(now-memory.LastAttempt>=2&&StartJumpPulse(route.Bot,true,direction.X,direction.Y,planned:true)){
      memory.LastAttempt=now;Console.WriteLine($"[ZRJumpRecovery] BOX APPROACH bot={route.Bot.PlayerName}; target={route.Cursor.TargetIndex+1}; rise={destination.Z-o.Z:F1}");
     }
    }
    return;
   }
  }
  // Once off a crouched platform, do not carry that platform's duck requirement onto the floor.
  if(required&&route.Traversal[route.Cursor.TargetIndex].Movement!="crouch"&&route.Cursor.LastReached>=0&&RouteCrouch.DroppedBelow(route.Points[route.Cursor.LastReached].Z,o.Z)){
   var roof=Trace.TraceHullShape(o,o,new Vector(-16,-16,0),new Vector(16,16,72),pawn,jumpCollision);
   if(!roof.DidHit()&&!roof.IsAllSolid){ClearCrouch(pawn);return;}
  }
  if(!required&&crouchInputs.ContainsKey(pawn.Handle)){
   var stand=Trace.TraceHullShape(o,o,new Vector(-16,-16,0),new Vector(16,16,72),pawn,jumpCollision);
   required=stand.DidHit()||stand.IsAllSolid;
  }
  if(!required){ClearCrouch(pawn);return;}
  Vector? goal=null;var target=route.Points[route.Cursor.TargetIndex];
  if(!route.Finished&&!route.LadderActive&&pawn.MoveType==MoveType_t.MOVETYPE_WALK&&Math.Pow(target.X-o.X,2)+Math.Pow(target.Y-o.Y,2)<=192*192&&Math.Abs(target.Z-o.Z)<=32){
   var corridor=Trace.TraceHullShape(new Vector(o.X,o.Y,o.Z),new Vector(target.X,target.Y,target.Z),new Vector(-16,-16,4),new Vector(16,16,54),pawn,jumpCollision);
   if(!corridor.DidHit()&&!corridor.IsAllSolid)goal=target;
  }
  // Follow the horizontal exit across the platform first; a diagonal trace to the lower floor hits the box itself.
  if(goal==null&&!route.Finished&&!route.LadderActive&&pawn.MoveType==MoveType_t.MOVETYPE_WALK&&RouteCrouch.LocalDrop(target.Z-o.Z)){
   float dx=target.X-o.X,dy=target.Y-o.Y,length=MathF.Sqrt(dx*dx+dy*dy);
   if(length>=1&&length<=192){
    float step=Math.Min(length,24);var ahead=new Vector(o.X+dx/length*step,o.Y+dy/length*step,o.Z);
    var corridor=Trace.TraceHullShape(o,ahead,new Vector(-16,-16,4),new Vector(16,16,54),pawn,jumpCollision);
    var support=Trace.TraceHullShape(new Vector(ahead.X,ahead.Y,o.Z+2),new Vector(ahead.X,ahead.Y,o.Z-96),new Vector(-4,-4,0),new Vector(4,4,2),pawn,jumpCollision);
    var entity=support.HitEntity();
    if(!corridor.DidHit()&&!corridor.IsAllSolid&&support.DidHit()&&!support.IsAllSolid&&support.Normal.Z>=.5f&&(!entity.IsValid||entity.DesignerName!="player"))goal=ahead;
   }
  }
  crouchInputs[pawn.Handle]=new(route.Bot,goal,now);
 }
 private void RegisterCrouchGuidance(){
  AddCommand("css_zr_crouch_status","Server console crouch movement diagnostics",(p,c)=>{
   if(p!=null)return;
   foreach(var route in automaticRoutes.Values){var pawn=route.Bot.PlayerPawn.Value;if(pawn is not {IsValid:true}||pawn.AbsOrigin is not {} o)continue;
    crouchInputs.TryGetValue(pawn.Handle,out var input);var target=route.Points[route.Cursor.TargetIndex];
    c.ReplyToCommand($"[ZRCrouch] bot={route.Bot.PlayerName}; point={route.Cursor.TargetIndex+1}; movement={route.Traversal[route.Cursor.TargetIndex].Movement}; target={target}; position={o}; goal={input?.Goal}; active={input!=null}; jumping={jumpSequences.ContainsKey(pawn.Handle)}; saved_points={route.Points.Length}");
   }
  });
  RegisterListener<Listeners.OnMapEnd>(ClearCrouches);
  RegisterEventHandler<EventRoundStart>((e,i)=>{ClearCrouches();return HookResult.Continue;});
  RegisterListener<Listeners.OnTick>(()=>{
   foreach(var pair in crouchInputs.ToArray()){
    var input=pair.Value;if(!input.Bot.IsValid||input.Bot.PlayerPawn.Value is not {IsValid:true,LifeState:0} pawn||pawn.Handle!=pair.Key){crouchInputs.Remove(pair.Key);continue;}
    if(Server.CurrentTime-input.Sampled>1||automaticMapEnding||routeRunning){ClearCrouch(pawn);continue;}
    if(pawn.Bot is not {} bot||pawn.MovementServices is not {} move)continue;
    if(jumpSequences.ContainsKey(pawn.Handle))continue;
    bot.IsCrouching=true;bot.ButtonFlags|=DuckMask;move.QueuedButtonDownMask|=DuckMask;move.QueuedButtonChangeMask|=DuckMask;
    if(input.Goal is not {} goal||pawn.AbsOrigin is not {} o||jumpSequences.ContainsKey(pawn.Handle)||breakableInputs.ContainsKey(pawn.Handle)||swimmingInputs.ContainsKey(pawn.Handle)||automaticRoutes.TryGetValue(pawn.Handle,out var route)&&route.LadderActive)continue;
    float dx=goal.X-o.X,dy=goal.Y-o.Y,yaw=MathF.Atan2(dy,dx)*180/MathF.PI;
    bot.LookYaw=yaw;bot.LookPitch=0;bot.InhibitLookAroundTimestamp=Server.CurrentTime+1;bot.LookAtSpot.X=goal.X;bot.LookAtSpot.Y=goal.Y;bot.LookAtSpot.Z=o.Z+pawn.ViewOffset.Z;bot.LookAtSpotTimestamp=Server.CurrentTime;bot.LookAtSpotDuration=.4f;
    pawn.EyeAngles.Y=yaw;pawn.V_angle.Y=yaw;bot.IsRunning=true;bot.ForwardSpeed=Config.ForwardSpeed;bot.LeftSpeed=0;move.CmdForwardMove=1;move.CmdLeftMove=0;
    bot.ButtonFlags=(bot.ButtonFlags&~MoveMask)|8;move.QueuedButtonDownMask=(move.QueuedButtonDownMask&~MoveMask)|8;move.QueuedButtonChangeMask|=MoveMask;
   }
  });
 }
}
