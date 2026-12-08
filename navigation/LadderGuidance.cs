using CounterStrikeSharp.API;
using CounterStrikeSharp.API.Core;
using CounterStrikeSharp.API.Modules.Utils;
namespace BotNav;
public partial class BotNavPlugin {
 private readonly Dictionary<nint,CCSPlayerController> guidedLadders=new();
 private const ulong LadderMoveMask=8|16|512|1024;
 private static void ClearLadderInput(CCSPlayerPawn pawn){
  if(pawn.Bot==null||pawn.MovementServices==null)return;
  pawn.Bot.ForwardSpeed=pawn.Bot.LeftSpeed=0;pawn.MovementServices.CmdForwardMove=pawn.MovementServices.CmdLeftMove=0;pawn.Bot.ButtonFlags&=~LadderMoveMask;
  pawn.MovementServices.QueuedButtonDownMask&=~LadderMoveMask;pawn.MovementServices.QueuedButtonChangeMask|=LadderMoveMask;
  pawn.Bot.LookAtSpotDuration=0;pawn.Bot.InhibitLookAroundTimestamp=Server.CurrentTime;
 }
 private void ClearLadderGuidance(){foreach(var pair in guidedLadders)if(pair.Value.IsValid&&pair.Value.PlayerPawn.Value is {IsValid:true} p&&p.Handle==pair.Key)ClearLadderInput(p);guidedLadders.Clear();}
 private void RegisterLadderGuidance(){
  RegisterListener<Listeners.OnMapEnd>(ClearLadderGuidance);
  RegisterListener<Listeners.OnTick>(()=>{
   var active=new HashSet<nint>();
   foreach(var route in automaticRoutes.Values.ToArray()){
    var controller=route.Bot;
    if(!controller.IsValid||controller.PlayerPawn.Value is not {IsValid:true,LifeState:0} pawn||pawn.Bot==null||pawn.MovementServices==null||pawn.AbsOrigin==null||route.Finished||automaticMapEnding||routeRunning||(pawn.Flags&32)!=0||pawn.MoveType is not (MoveType_t.MOVETYPE_WALK or MoveType_t.MOVETYPE_LADDER))continue;
    var o=pawn.AbsOrigin;int index=route.Cursor.TargetIndex;if(index>=route.Traversal.Length)continue;
    var instruction=route.Traversal[index];var target=route.Points[index];float now=Server.CurrentTime;
    float dx=target.X-o.X,dy=target.Y-o.Y,horizontal=MathF.Sqrt(dx*dx+dy*dy);
    bool ladder=instruction.Movement=="ladder";
    var approach=LadderApproachSteering.Calculate(dx,dy,instruction.LadderYaw??route.LadderYaw);
    bool mountReady=false;
    if(!route.LadderActive&&ladder&&now>=route.LadderRetryAfter&&horizontal<=320){
     bool attached=pawn.MoveType==MoveType_t.MOVETYPE_LADDER;float? baseHeight=LadderApproachSteering.BaseHeight(route.Graph,index);
     bool rightFloor=baseHeight.HasValue?MathF.Abs(o.Z-baseHeight.Value)<=48:target.Z-o.Z<=256;
     if(attached)mountReady=true;
     else if(rightFloor&&(pawn.Flags&1)!=0&&approach.ForwardGap>=-12){
      var corridor=Trace.TraceHullShape(new Vector(o.X,o.Y,o.Z+2),new Vector(target.X,target.Y,o.Z+2),new Vector(-16,-16,0),new Vector(16,16,72),pawn,jumpCollision);
      mountReady=!corridor.DidHit()&&!corridor.IsAllSolid;
      if(mountReady)foreach(float part in new[]{.25f,.5f,.75f,1f}){
       float x=o.X+dx*part,y=o.Y+dy*part;var support=Trace.TraceHullShape(new Vector(x,y,o.Z+20),new Vector(x,y,o.Z-32),new Vector(-8,-8,0),new Vector(8,8,2),pawn,jumpCollision);
       if(!support.DidHit()||support.IsAllSolid||support.Normal.Z<.5f||MathF.Abs(support.EndPos.Z-o.Z)>18){mountReady=false;break;}
      }
     }
    }
    if(!route.LadderActive&&mountReady&&target.Z-o.Z is >=-24 and <=1200){
     route.LadderActive=true;route.LadderStarted=now;route.LadderYaw=instruction.LadderYaw!.Value;route.LadderAttached=false;route.LadderExiting=false;route.LadderAimYaw=pawn.EyeAngles.Y;route.LastLadderAim=now;route.LadderPeakZ=o.Z;
     Console.WriteLine($"[ZRNavigation] LADDER BEGIN bot={controller.PlayerName}; point={index+1}; facing={route.LadderYaw:F1}; position={o}");
    }
    if(!route.LadderActive)continue;
    route.LadderPeakZ=MathF.Max(route.LadderPeakZ,o.Z);
    bool detached=pawn.MoveType==MoveType_t.MOVETYPE_WALK&&(pawn.Flags&1)!=0&&(ladder&&horizontal>128||o.Z<route.LadderPeakZ-64);
    if(detached){
     route.LadderActive=false;route.LadderRetryAfter=now+10;
     Console.WriteLine($"[ZRNavigation] LADDER ABANDON bot={controller.PlayerName}; reason=left-ladder; position={o}");
     RejoinGroundRoute(route,pawn,now,"left-ladder");continue;
    }

    if(pawn.MoveType==MoveType_t.MOVETYPE_LADDER)route.LadderAttached=true;
    bool timeout=now-route.LadderStarted>20;
    bool landed=!ladder&&pawn.MoveType==MoveType_t.MOVETYPE_WALK&&(pawn.Flags&1)!=0&&MathF.Abs(target.Z-o.Z)<24&&horizontal<=128;
    if(timeout||landed){route.LadderActive=false;route.LadderRetryAfter=now+10;route.LastIssue=-100;Console.WriteLine($"[ZRNavigation] LADDER END bot={controller.PlayerName}; timeout={timeout}; position={o}");continue;}
    active.Add(pawn.Handle);guidedLadders[pawn.Handle]=controller;
    // Stay aligned to the climbing face; only steer off toward the saved landing when its standing space is clear.
    float yaw=route.LadderYaw,pitch=-60;

    if(!route.LadderExiting&&!ladder&&MathF.Abs(target.Z-o.Z)<=48&&horizontal<=192){
     var exit=Trace.TraceHullShape(new Vector(o.X,o.Y,o.Z+2),new Vector(target.X,target.Y,target.Z+2),new Vector(-16,-16,0),new Vector(16,16,72),pawn,jumpCollision);
     var floor=Trace.TraceHullShape(new Vector(target.X,target.Y,target.Z+18),new Vector(target.X,target.Y,target.Z-24),new Vector(-8,-8,0),new Vector(8,8,2),pawn,jumpCollision);
     if(!exit.DidHit()&&!exit.IsAllSolid&&floor.DidHit()&&!floor.IsAllSolid&&floor.Normal.Z>=.5f){route.LadderExitYaw=MathF.Atan2(dy,dx)*180/MathF.PI;route.LadderExiting=true;Console.WriteLine($"[ZRNavigation] LADDER EXIT bot={controller.PlayerName}; point={index+1}; yaw={route.LadderExitYaw:F1}; position={o}");}
    }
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
    ulong pressed=0;if(forward>.1f)pressed|=8;else if(forward<-.1f)pressed|=16;if(left>.1f)pressed|=512;else if(left<-.1f)pressed|=1024;
    bot.ButtonFlags=(bot.ButtonFlags&~LadderMoveMask)|pressed;pawn.MovementServices.QueuedButtonDownMask=(pawn.MovementServices.QueuedButtonDownMask&~LadderMoveMask)|pressed;pawn.MovementServices.QueuedButtonChangeMask|=LadderMoveMask;
   }
   foreach(var key in guidedLadders.Keys.Where(k=>!active.Contains(k)).ToArray()){
    var c=guidedLadders[key];if(c.IsValid&&c.PlayerPawn.Value is {IsValid:true} p&&p.Handle==key)ClearLadderInput(p);guidedLadders.Remove(key);
   }
  });
 }
}
