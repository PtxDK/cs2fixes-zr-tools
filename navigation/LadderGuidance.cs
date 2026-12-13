using CounterStrikeSharp.API;
using CounterStrikeSharp.API.Core;
using CounterStrikeSharp.API.Modules.Utils;
namespace BotNav;
public partial class BotNavPlugin {
 private readonly Dictionary<nint,CCSPlayerController> guidedLadders=new();
 private readonly TraceOptions ladderGeometry=new(){InteractsAs=Contents.Player,InteractsWith=Masks.All,InteractsExclude=Contents.Trigger|Contents.Player|Contents.Npc};
 private const ulong LadderMoveMask=8|16|512|1024;
 private static void ClearLadderInput(CCSPlayerPawn pawn){
  if(pawn.Bot==null||pawn.MovementServices==null)return;
  pawn.Bot.ForwardSpeed=pawn.Bot.LeftSpeed=0;pawn.MovementServices.CmdForwardMove=pawn.MovementServices.CmdLeftMove=0;pawn.Bot.ButtonFlags&=~(LadderMoveMask|JumpMask);
  pawn.MovementServices.QueuedButtonDownMask&=~(LadderMoveMask|JumpMask);pawn.MovementServices.QueuedButtonChangeMask|=LadderMoveMask|JumpMask;
  pawn.Bot.LookAtSpotDuration=0;pawn.Bot.InhibitLookAroundTimestamp=Server.CurrentTime;
 }
 private void ClearLadderGuidance(){foreach(var pair in guidedLadders)if(pair.Value.IsValid&&pair.Value.PlayerPawn.Value is {IsValid:true} p&&p.Handle==pair.Key)ClearLadderInput(p);guidedLadders.Clear();}
 private void RegisterLadderGuidance(){
  AddCommand("css_zr_ladder_status","Server console ladder exit clearance diagnostics",(p,c)=>{
   if(p!=null)return;
   foreach(var route in automaticRoutes.Values){var pawn=route.Bot.PlayerPawn.Value;if(pawn is not {IsValid:true,LifeState:0}||pawn.AbsOrigin is not {} o)continue;
    int index=route.Cursor.TargetIndex;var target=route.Points[index];if(!route.LadderActive&&route.Traversal[index].Movement!="ladder"&&pawn.MoveType!=MoveType_t.MOVETYPE_LADDER)continue;
    bool crouch=route.Traversal[index].Movement=="crouch";int exitIndex=crouch?TraversalRecovery.PipeExit(route.Graph,index,o.X,o.Y,route.LadderYaw):index;target=route.Points[exitIndex];var floor=Trace.TraceHullShape(new Vector(target.X,target.Y,target.Z+18),new Vector(target.X,target.Y,target.Z-24),new Vector(-8,-8,0),new Vector(8,8,2),pawn,ladderGeometry);
    var end=new Vector(target.X,target.Y,crouch&&floor.DidHit()?floor.EndPos.Z+.03125f:target.Z+2);var from=new Vector(o.X,o.Y,o.Z+(crouch?0:2));var mins=new Vector(-16,-16,crouch?4:0);var maxs=new Vector(16,16,crouch?54:72);
    var occupied=Trace.TraceHullShape(from,end,mins,maxs,pawn,jumpCollision);var geometry=Trace.TraceHullShape(from,end,mins,maxs,pawn,ladderGeometry);
    c.ReplyToCommand($"[ZRLadder] bot={route.Bot.PlayerName}; point={index+1}; movement={route.Traversal[index].Movement}; exit_point={exitIndex+1}; active={route.LadderActive}; exiting={route.LadderExiting}; pos={o}; target={end}; original_hit={occupied.DidHit()}; original_entity={(occupied.HitEntity().IsValid?occupied.HitEntity().DesignerName:"world/none")}; geometry_hit={geometry.DidHit()}; geometry_solid={geometry.IsAllSolid}; geometry_entity={(geometry.HitEntity().IsValid?geometry.HitEntity().DesignerName:"world/none")}; floor={floor.DidHit()&&!floor.IsAllSolid}; floor_z={floor.EndPos.Z:F3}");
   }
  });
  RegisterListener<Listeners.OnMapEnd>(ClearLadderGuidance);
  RegisterListener<Listeners.OnTick>(()=>{
   var active=new HashSet<nint>();
   foreach(var route in automaticRoutes.Values.ToArray()){
    var controller=route.Bot;
    if(!controller.IsValid||controller.PlayerPawn.Value is not {IsValid:true,LifeState:0} pawn||pawn.Bot==null||pawn.MovementServices==null||pawn.AbsOrigin==null||route.Finished||route.JumpReanchorPending||automaticMapEnding||routeRunning||(pawn.Flags&32)!=0||pawn.MoveType is not (MoveType_t.MOVETYPE_WALK or MoveType_t.MOVETYPE_LADDER))continue;
    var o=pawn.AbsOrigin;int index=route.Cursor.TargetIndex;if(index>=route.Traversal.Length)continue;
    var instruction=route.Traversal[index];var target=route.Points[index];float now=Server.CurrentTime;
    float dx=target.X-o.X,dy=target.Y-o.Y,horizontal=MathF.Sqrt(dx*dx+dy*dy);
    bool ladder=instruction.Movement=="ladder";
    int priorLadder=route.Graph.Previous[index].FirstOrDefault(i=>route.Traversal[i].Movement=="ladder",-1);
    bool adoptExit=!ladder&&priorLadder>=0&&pawn.MoveType==MoveType_t.MOVETYPE_LADDER;
    int direction=route.Graph.DescendingLadders[ladder?index:priorLadder>=0?priorLadder:index]?-1:1;
    float face=instruction.LadderYaw??(priorLadder>=0?route.Traversal[priorLadder].LadderYaw:null)??route.LadderYaw;
    var approach=LadderApproachSteering.Calculate(dx,dy,instruction.LadderYaw??route.LadderYaw);
    bool mountReady=false;
    if(!route.LadderActive&&(ladder||adoptExit)&&now>=route.LadderRetryAfter&&horizontal<=320&&now-route.LastLadderMountProbe>=.25f){
     route.LastLadderMountProbe=now;
     bool attached=pawn.MoveType==MoveType_t.MOVETYPE_LADDER;float? baseHeight=LadderApproachSteering.BaseHeight(route.Graph,index);
     bool rightFloor=baseHeight.HasValue?MathF.Abs(o.Z-baseHeight.Value)<=48:target.Z-o.Z<=256;
     if(attached)mountReady=true;
     else if(rightFloor&&(pawn.Flags&1)!=0&&approach.ForwardGap>=-12){
      var corridor=Trace.TraceHullShape(new Vector(o.X,o.Y,o.Z),new Vector(target.X,target.Y,o.Z),new Vector(-16,-16,4),new Vector(16,16,pawn.Bot.IsCrouching?54:72),pawn,ladderGeometry);
      mountReady=!corridor.DidHit()&&!corridor.IsAllSolid;
      if(mountReady)foreach(float part in new[]{.25f,.5f,.75f,1f}){
       float x=o.X+dx*part,y=o.Y+dy*part;var support=Trace.TraceHullShape(new Vector(x,y,o.Z+20),new Vector(x,y,o.Z-32),new Vector(-8,-8,0),new Vector(8,8,2),pawn,ladderGeometry);
       if(!support.DidHit()||support.IsAllSolid||support.Normal.Z<.5f||MathF.Abs(support.EndPos.Z-o.Z)>18){mountReady=false;break;}
      }
     }
    }
    if(!route.LadderActive&&mountReady&&direction*(target.Z-o.Z) is >=-24 and <=1200){
     route.LadderActive=true;route.LadderStarted=now;route.LadderYaw=face;route.LadderDirection=direction;route.LadderExitJumped=false;route.LadderExitJumpAt=-100;route.LadderAttached=false;route.LadderExiting=false;route.LadderAimYaw=pawn.EyeAngles.Y;route.LastLadderAim=now;route.LadderPeakZ=o.Z;
     Console.WriteLine($"[ZRNavigation] LADDER BEGIN bot={controller.PlayerName}; point={index+1}; direction={route.LadderDirection}; facing={route.LadderYaw:F1}; position={o}");
    }
    if(!route.LadderActive)continue;
    route.LadderPeakZ=MathF.Max(route.LadderPeakZ,o.Z);
    bool detached=pawn.MoveType==MoveType_t.MOVETYPE_WALK&&(pawn.Flags&1)!=0&&(ladder&&horizontal>128||route.LadderDirection>0&&o.Z<route.LadderPeakZ-64);
    if(detached){
     route.LadderActive=false;route.LadderRetryAfter=now+10;
     Console.WriteLine($"[ZRNavigation] LADDER ABANDON bot={controller.PlayerName}; reason=left-ladder; position={o}");
     RejoinGroundRoute(route,pawn,now,"left-ladder");continue;
    }

    if(pawn.MoveType==MoveType_t.MOVETYPE_LADDER)route.LadderAttached=true;
    bool timeout=now-route.LadderStarted>20;
    bool landed=!ladder&&pawn.MoveType==MoveType_t.MOVETYPE_WALK&&(pawn.Flags&1)!=0&&MathF.Abs(target.Z-o.Z)<24&&horizontal<=(instruction.Movement=="crouch"?28:128);
    if(timeout||landed){route.LadderActive=false;route.LadderRetryAfter=now+10;route.LastIssue=-100;Console.WriteLine($"[ZRNavigation] LADDER END bot={controller.PlayerName}; timeout={timeout}; position={o}");continue;}
    active.Add(pawn.Handle);guidedLadders[pawn.Handle]=controller;
    // Stay aligned to the climbing face; only steer off toward the saved landing when its standing space is clear.
    float yaw=route.LadderYaw,pitch=route.LadderDirection>0?-60:60;

    if(!route.LadderExiting&&!ladder&&MathF.Abs(target.Z-o.Z)<=48&&horizontal<=192&&now-route.LastLadderExitProbe>=.25f){
     route.LastLadderExitProbe=now;bool crouch=instruction.Movement=="crouch";
     int exitIndex=crouch?TraversalRecovery.PipeExit(route.Graph,index,o.X,o.Y,route.LadderYaw):index;var exitTarget=route.Points[exitIndex];
     var floor=Trace.TraceHullShape(new Vector(exitTarget.X,exitTarget.Y,exitTarget.Z+18),new Vector(exitTarget.X,exitTarget.Y,exitTarget.Z-24),new Vector(-8,-8,0),new Vector(8,8,2),pawn,ladderGeometry);
     float exitZ=crouch&&floor.DidHit()?floor.EndPos.Z+.03125f:exitTarget.Z+2;
     var exit=Trace.TraceHullShape(new Vector(o.X,o.Y,o.Z+(crouch?0:2)),new Vector(exitTarget.X,exitTarget.Y,exitZ),new Vector(-16,-16,crouch?4:0),new Vector(16,16,crouch?54:72),pawn,ladderGeometry);
     if(!exit.DidHit()&&!exit.IsAllSolid&&floor.DidHit()&&!floor.IsAllSolid&&floor.Normal.Z>=.5f){route.LadderExitYaw=MathF.Atan2(exitTarget.Y-o.Y,exitTarget.X-o.X)*180/MathF.PI;route.LadderExiting=true;route.LadderExitStarted=now;Console.WriteLine($"[ZRNavigation] LADDER EXIT bot={controller.PlayerName}; point={index+1}; crouch={crouch}; exit_point={exitIndex+1}; yaw={route.LadderExitYaw:F1}; position={o}");}
    }
    if(route.LadderExiting&&instruction.Movement=="crouch"&&pawn.MoveType==MoveType_t.MOVETYPE_LADDER&&!route.LadderExitJumped&&now-route.LadderExitStarted>=.6f){route.LadderExitJumped=true;route.LadderExitJumpAt=now;Console.WriteLine($"[ZRNavigation] LADDER DISMOUNT bot={controller.PlayerName}; point={index+1}; crouch=True; position={o}");}
    if(route.LadderExiting){yaw=route.LadderExitYaw;pitch=-20;}
    float moveX=MathF.Cos(yaw*MathF.PI/180),moveY=MathF.Sin(yaw*MathF.PI/180),speed=250;
    if(ladder&&!route.LadderAttached&&pawn.MoveType==MoveType_t.MOVETYPE_WALK){moveX=approach.X;moveY=approach.Y;if(approach.Aligning)speed=140;}
    route.LadderAimYaw=LadderExitSteering.Turn(route.LadderAimYaw,yaw,now-route.LastLadderAim);route.LastLadderAim=now;yaw=route.LadderAimYaw;
    var bot=pawn.Bot;float radians=yaw*MathF.PI/180;
    bot.LookPitch=pitch;bot.LookYaw=yaw;bot.InhibitLookAroundTimestamp=now+1;
    bot.LookAtSpot.X=o.X+MathF.Cos(radians)*96;bot.LookAtSpot.Y=o.Y+MathF.Sin(radians)*96;bot.LookAtSpot.Z=o.Z+pawn.ViewOffset.Z+96*MathF.Tan(-pitch*MathF.PI/180);
    bot.LookAtSpotTimestamp=now;bot.LookAtSpotDuration=.5f;bot.LookAtSpotClearIfClose=false;bot.LookAtSpotAttack=false;
    pawn.EyeAngles.X=pitch;pawn.EyeAngles.Y=yaw;pawn.V_angle.X=pitch;pawn.V_angle.Y=yaw;
    float forward=moveX*MathF.Cos(radians)+moveY*MathF.Sin(radians),left=-moveX*MathF.Sin(radians)+moveY*MathF.Cos(radians);
    bot.ForwardSpeed=forward*speed;bot.LeftSpeed=left*speed;bot.IsRunning=true;
    pawn.MovementServices.CmdForwardMove=forward;pawn.MovementServices.CmdLeftMove=left;
    if(route.LadderExitJumped){if(now-route.LadderExitJumpAt<.1f){bot.ButtonFlags|=JumpMask;pawn.MovementServices.QueuedButtonDownMask|=JumpMask;}else{bot.ButtonFlags&=~JumpMask;pawn.MovementServices.QueuedButtonDownMask&=~JumpMask;}pawn.MovementServices.QueuedButtonChangeMask|=JumpMask;}
    ulong pressed=0;if(forward>.1f)pressed|=8;else if(forward<-.1f)pressed|=16;if(left>.1f)pressed|=512;else if(left<-.1f)pressed|=1024;
    bot.ButtonFlags=(bot.ButtonFlags&~LadderMoveMask)|pressed;pawn.MovementServices.QueuedButtonDownMask=(pawn.MovementServices.QueuedButtonDownMask&~LadderMoveMask)|pressed;pawn.MovementServices.QueuedButtonChangeMask|=LadderMoveMask;
   }
   foreach(var key in guidedLadders.Keys.Where(k=>!active.Contains(k)).ToArray()){
    var c=guidedLadders[key];if(c.IsValid&&c.PlayerPawn.Value is {IsValid:true} p&&p.Handle==key)ClearLadderInput(p);guidedLadders.Remove(key);
   }
  });
 }
}
