using CounterStrikeSharp.API;
using CounterStrikeSharp.API.Core;
using CounterStrikeSharp.API.Modules.Utils;
using CounterStrikeSharp.API.Modules.Timers;
using System.Text.Json;
using Nvm.Routes;
namespace BotNav;
public partial class BotNavPlugin {
 private sealed class AutomaticRoute {
  public HillRun? Hill;
  public readonly DirectApproachWatch SwimStall=new();
  public Vector? BoxRunUp;public int BoxTakeoff=-1;public float BoxRetryUntil,NextBoxRetry;
  public readonly DirectApproachWatch DirectApproach=new(),CrawlAlignmentWatch=new();
  public readonly PositionJumpWatch PositionWatch=new();
  public readonly FallLandingWatch FallWatch=new();
  public readonly FailedApproachWatch FailedApproach=new();public Vector? FailedApproachGoal;public int FailedApproachPoint=-1;
  public RouteGraph? JumpReanchorGraph;public bool JumpReanchorPending;
  public float LastCrawlAlignmentProbe=-100,CrawlAlignUntil;public int CrawlSideAttempt;public Vector? CrawlAlignmentGoal;public int CrawlAlignmentTarget=-1;
  public Vector? DropColumn;public float DropFloorZ,DropStarted,LastDropProbe=-100;

  public required bool[] Inclined;public bool NarrowLane;public float NextLevelProbe,NextLandingProbe,NextBypass,StackReleasedUntil,TakeoffApproachUntil,NextSwimRejoin;
  public required CCSPlayerController Bot;
  public required Vector[] Points;
  public required RouteGraph Graph;
  public int GroundTarget=-1;
  public float GroundBest=float.PositiveInfinity,GroundProgress,GroundRejoinAfter,LadderPeakZ;
  public GraphPoint[] Traversal=Array.Empty<GraphPoint>();
  public bool LadderActive,LadderAttached,LadderExiting;
  public float LastLadderMountProbe=-100,LastLadderExitProbe=-100,LadderExitStarted,LadderExitJumpAt=-100,LadderExitFloorZ,LadderExitSideX,LadderExitSideY,LadderExitStartX,LadderExitStartY;
  public bool LadderExitJumped;public int LadderDirection=1;
  public float LadderYaw,LadderStarted,LadderRetryAfter,LadderExitYaw,LadderAimYaw,LastLadderAim;
  public required GraphCursor Cursor;
  public int Stage=>Cursor.Stage;
  public bool Finished=>Cursor.Finished;
  public float LastDeckLog=-100;
  public float LastVisible=-100,LastIssue,LastProgress;
  public bool Pursuing,RecoveryWaiting,SlowWalking,WaitingAtPoint;public int DockNode=-1;public float DockStarted,DockHeldUntil;public int WaitNode=-1;public float StackUntil;public float WaitProbeAt=-100;public uint RideGround;public float RideStarted;
  public float NextSegmentProbe,NextBoxProbe;
  public float LipProbeAfter,LipUntil,LipX,LipY;
  public int LipIndex=-1;
  public float LastStandNote=-100;
  public float LiftHitAt=-100,LiftBaseZ,LastLiftNote=-100;public int LiftTarget=-1;
  public float EnemyX,EnemyY,EnemyZ,LastDiagnostic,LastDamage=-100;
  public bool HasEnemyPosition;
 }
 private readonly Dictionary<nint,AutomaticRoute> automaticRoutes=new();
 private CounterStrikeSharp.API.Modules.Timers.Timer? automaticRouteTimer;
 private bool automaticMapEnding;
 private string automaticRouteError="";
 private void RegisterAutomaticRoutes(){
  RegisterBreakableDiagnostics();
  RegisterListener<Listeners.OnMapStart>(_=>{automaticMapEnding=false;ClearSwimming();ClearBreakables();automaticRoutes.Clear();automaticRouteError="";});
  RegisterListener<Listeners.OnMapEnd>(()=>{automaticMapEnding=true;ClearSwimming();ClearBreakables();automaticRoutes.Clear();});
  RegisterEventHandler<EventRoundStart>((e,i)=>{ClearSwimming();ClearBreakables();automaticRoutes.Clear();automaticRouteError="";return HookResult.Continue;});
  RegisterEventHandler<EventPlayerSpawn>((e,i)=>{
   var bot=e.Userid;
   if(bot is {IsValid:true,IsBot:true}){
    foreach(var key in automaticRoutes.Where(pair=>pair.Value.Bot.Handle==bot.Handle).Select(pair=>pair.Key).ToArray())automaticRoutes.Remove(key);

    Console.WriteLine($"[ZRNavigation] AUTO RESET bot={bot.PlayerName}; reason=spawn");
   }
   return HookResult.Continue;
  });
  RegisterEventHandler<EventPlayerTeam>((e,i)=>{
   var bot=e.Userid;if(bot is {IsValid:true,IsBot:true}){
    foreach(var key in automaticRoutes.Where(pair=>pair.Value.Bot.Handle==bot.Handle).Select(pair=>pair.Key).ToArray())automaticRoutes.Remove(key);

    Console.WriteLine($"[ZRNavigation] AUTO RESET bot={bot.PlayerName}; new_team={e.Team}; reason=team-change");
   }
   return HookResult.Continue;
  });
  RegisterEventHandler<EventPlayerHurt>((e,i)=>{
   var bot=e.Userid;
   if(bot is {IsValid:true,IsBot:true,TeamNum:2 or 3} && bot.PlayerPawn.Value is {IsValid:true} pawn && automaticRoutes.TryGetValue(pawn.Handle,out var route)){
    route.LastDamage=Server.CurrentTime;
    if(e.DmgHealth>=100&&pawn.AbsOrigin is {} pos&&e.Attacker is not {IsValid:true}){
     if(route.LiftTarget!=route.Cursor.TargetIndex||route.LastDamage-route.LiftHitAt>=3){
      route.LiftTarget=route.Cursor.TargetIndex;route.LiftBaseZ=pos.Z;route.LiftHitAt=route.LastDamage;
     }
    }
    if(Server.CurrentTime-route.LastDiagnostic>=1){route.LastDiagnostic=Server.CurrentTime;Console.WriteLine($"[ZRNavigation] AUTO HURT bot={bot.PlayerName}; damage={e.DmgHealth}; point={route.Stage+1}; pursuing={route.Pursuing}; position={pawn.AbsOrigin}; task={TaskName(NavMem.ReadInt(pawn.Bot!.Handle,NavMem.Task))}");}
   }
   return HookResult.Continue;
  });
  automaticRouteTimer=AddTimer(.25f,TickAutomaticRoutes,TimerFlags.REPEAT);
 }
 // One immutable graph per update, even if a whole wave spawns together.
 // Existing cursors retain their graph until respawn or a position jump.
 private RouteGraph? sampledGraph;
 private bool sampledThisUpdate;
 private RouteGraph? ReadAutomaticPoints(){
  if(sampledThisUpdate)return sampledGraph;
  sampledThisUpdate=true;
  sampledGraph=null;
  try{
   string file=Path.GetFullPath(Path.Combine(ModuleDirectory,"../../configs/plugins/ZRTools/routes",Server.MapName+".draft.json"));
   if(!File.Exists(file))return null;
   var graph=RouteGraph.Parse(File.ReadAllText(file),Server.MapName);
   sampledGraph=graph.Points.Length<2?null:graph;return sampledGraph;
  }catch(Exception e){if(automaticRouteError!=e.Message){Console.WriteLine("[ZRNavigation] AUTO route unavailable: "+e.Message);automaticRouteError=e.Message;}return null;}
 }
 private void TickAutomaticRoutes(){
  if(automaticMapEnding||!Config.EnableAutomaticSavedRoutes||!_moveToReady||!NavMem.Ready)return;
  sampledThisUpdate=false;
  UpdateSoloTrial();
  var live=new HashSet<nint>();
  foreach(var bot in Utilities.GetPlayers().Where(p=>p.IsBot&&p.TeamNum is 2 or 3)){
   if(soloTrial is {Bot:null})continue;
   if(AppDomain.CurrentDomain.GetData("Nvm.ZRTools.CTActor") is nint ctHandle&&ctHandle==bot.Handle)continue;
   if(bot.PlayerPawn.Value is not {IsValid:true,LifeState:0} pawn||pawn.Bot==null||pawn.AbsOrigin==null)continue;
   live.Add(pawn.Handle);var o=pawn.AbsOrigin;float now=Server.CurrentTime;
   if(automaticRoutes.TryGetValue(pawn.Handle,out var route)&&(!route.Bot.IsValid||route.Bot.Handle!=bot.Handle)){automaticRoutes.Remove(pawn.Handle);route=null;}
   if(route==null){
    var graph=ReadAutomaticPoints();if(graph==null)continue;
    int nearest=graph.Nearest(o.X,o.Y,o.Z);
    var points=graph.Points.Select(q=>new Vector(q.X,q.Y,q.Z)).ToArray();
    route=new(){Bot=bot,Points=points,Graph=graph,Inclined=RouteTerrain.InclinedClimbs(graph),Traversal=graph.Points,Cursor=new GraphCursor(graph,nearest),LastProgress=now,LastIssue=-100};automaticRoutes[pawn.Handle]=route;
    Console.WriteLine($"[ZRNavigation] AUTO BEGIN bot={bot.PlayerName}; point={nearest+1}; points={points.Length}; team={bot.TeamNum}; no_teleport=True");
   }

   route.Bot=bot;
   if(UpdatePositionJump(route,pawn,now))continue;
   if(TryRecoverFall(route,pawn,now))continue;
   ProbeClimbClearance(route,pawn,now);
   if(UpdateWaitPoint(route,pawn,now))continue;
   if(pawn.MoveType==MoveType_t.MOVETYPE_LADDER){
    bool advanced=route.Cursor.FollowConnectedClimb(o.X,o.Y,o.Z);
    // A fall can end on a different ladder after guidance already cleared its peak.
    int lower=!advanced&&(o.Z<route.LadderPeakZ-96||route.Inclined[route.Cursor.TargetIndex]&&route.Traversal[route.Cursor.TargetIndex].Z-o.Z>320)?route.Cursor.LowerClimb(o.X,o.Y,o.Z):-1;
    if(advanced||lower>=0&&route.Cursor.RecoverAt(lower)){
     route.LadderActive=route.LadderAttached=route.LadderExiting=false;route.LadderRetryAfter=0;route.LadderPeakZ=o.Z;route.LastIssue=-100;route.LastProgress=now;
     Console.WriteLine($"[ZRNavigation] LADDER TRANSFER bot={bot.PlayerName}; next={route.Cursor.TargetIndex+1}; fall={lower>=0}");
    }
   }
   if(route.RecoveryWaiting){
    int nearby=NearestAllowedRoutePoint(route,o);
    if(nearby<0){if(now-route.LastIssue>=1){InvokeMoveTo(pawn.Bot,o.X,o.Y,o.Z,RouteType.Fastest);route.LastIssue=now;}continue;}
    route.Cursor.RecoverAt(nearby);route.RecoveryWaiting=false;route.LastIssue=-100;route.LastProgress=now;
   }
   if(UpdateBoxRetry(route,pawn,now))continue;
   route.SlowWalking=RouteSlow.Required(route.Graph,route.Cursor.LastReached,route.Cursor.TargetIndex,route.Finished,o.X,o.Y,o.Z);
   UpdateCrouchRoute(route,pawn,now);
   if(UpdateAttackPointRoute(route,pawn,now)){cornerInputs.Remove(pawn.Handle);continue;}
   var enemy=pawn.Bot.Enemy.Value;
   bool visible=!route.LadderActive&&bot.TeamNum==2&&pawn.Bot.IsEnemyVisible&&enemy is {IsValid:true,LifeState:0}&&enemy.TeamNum==3;
   if(visible){route.LastVisible=now;if(enemy!.AbsOrigin is {} eo){route.EnemyX=eo.X;route.EnemyY=eo.Y;route.EnemyZ=eo.Z;route.HasEnemyPosition=true;}}
   var destination=route.Points[route.Cursor.TargetIndex];
   route.NarrowLane=!route.Finished&&IsNarrowApproach(route,pawn,o,destination);
   bool ignoreSight=AppDomain.CurrentDomain.GetData("Nvm.ZRTools.CTActor") is nint||route.NarrowLane||route.Cursor.RouteLocked;
   if(ignoreSight){route.LastVisible=-100;route.HasEnemyPosition=false;}
   bool pursuing=!ignoreSight&&visible;
   if(pursuing)route.LastProgress=now;
   bool resume=route.Pursuing&&!pursuing;route.Pursuing=pursuing;
   if(GuideHill(route,pawn,now))continue;
   bool Accessible(int index){
    if(route.Traversal[index].Movement=="ladder")return true;
    var point=route.Points[index];var trace=Trace.TraceEndShape(new Vector(o.X,o.Y,o.Z+36),new Vector(point.X,point.Y,point.Z+36),pawn,jumpCollision);
    var entity=trace.HitEntity();return !trace.IsAllSolid&&(!trace.DidHit()||entity.IsValid&&entity.DesignerName=="player");
   }
   bool jumpInProgress=jumpSequences.ContainsKey(pawn.Handle);
   if(!pursuing&&!route.Finished&&!jumpInProgress&&!route.LadderActive&&route.FailedApproachGoal==null&&
      !breakableInputs.ContainsKey(pawn.Handle)&&pawn.MoveType==MoveType_t.MOVETYPE_WALK&&
      (pawn.Flags&33)==1&&pawn.WaterLevel<.4f&&now>=route.NextLandingProbe&&
      (now-route.LastProgress>=.75f||route.Cursor.RecoveryAnchor>=0)){
    route.NextLandingProbe=now+.75f;
    int old=route.Cursor.Stage;
    if(route.Cursor.RedirectMissingLanding(i=>MissingLanding(pawn,o,route.Points[i]),i=>ClearLandingPath(pawn,o,route.Points[i]))){
     destination=route.Points[route.Cursor.TargetIndex];
     pendingTakeoffs.Remove(pawn.Handle);recoveryMemory.Remove(pawn.Handle);cornerInputs.Remove(pawn.Handle);
     route.LastProgress=route.GroundProgress=now;route.LastIssue=-100;route.GroundTarget=-1;

     Console.WriteLine($"[ZRNavigation] MISSING LANDING bot={bot.PlayerName}; old={old+1}; goal={route.Cursor.TargetIndex+1}");
    }
   }
   bool jumpTakeoff=route.Traversal[route.Cursor.TargetIndex].Movement=="jump";
   bool awaitLanding=route.FailedApproachGoal!=null||jumpInProgress||breakableInputs.ContainsKey(pawn.Handle)||jumpTakeoff&&((pawn.Flags&33)!=1||pawn.MoveType!=MoveType_t.MOVETYPE_WALK)||LadderExitSteering.AwaitLanding(route.Traversal[route.Cursor.TargetIndex].Movement!="ladder",route.LadderActive,pawn.MoveType==MoveType_t.MOVETYPE_LADDER,pawn.MoveType==MoveType_t.MOVETYPE_WALK,(pawn.Flags&1)!=0);
   bool narrow=route.NarrowLane||route.Inclined[route.Cursor.TargetIndex];
   if(jumpTakeoff&&(!awaitLanding||(!jumpInProgress&&!route.LadderActive&&route.FailedApproachGoal==null&&!breakableInputs.ContainsKey(pawn.Handle)&&SwimmingSteering.Active(pawn.WaterLevel,OldWaterLevel(pawn),(pawn.Flags&32)!=0,pawn.MoveType==MoveType_t.MOVETYPE_WALK)))&&!pursuing&&now-route.LastProgress>1&&now>=route.GroundRejoinAfter){
    int approach=route.Cursor.LowerTakeoffApproach(o.X,o.Y,o.Z,Accessible);
    if(approach<0&&!route.LadderActive&&pawn.WaterLevel<.4f&&(pawn.Flags&33)==1&&now>=route.NextBoxProbe){
     route.NextBoxProbe=now+1;
     approach=route.Cursor.LowerBoxRunUp(o.X,o.Y,o.Z,i=>ClearLandingPath(pawn,o,route.Points[i]));
    }
    if(approach>=0&&route.Cursor.RecoverAt(approach)){
     route.LastProgress=now;route.LastIssue=-100;route.GroundRejoinAfter=now+3;
     recoveryMemory.Remove(pawn.Handle);
     Console.WriteLine($"[ZRNavigation] TAKEOFF REJOIN bot={bot.PlayerName}; approach={approach+1}");
    }
   }
   if(jumpTakeoff&&!awaitLanding&&!route.Finished&&!pursuing&&
      Math.Pow(destination.X-o.X,2)+Math.Pow(destination.Y-o.Y,2)<=128*128&&Math.Abs(destination.Z-o.Z)<=60&&Accessible(route.Cursor.TargetIndex)){
    pendingTakeoffs[pawn.Handle]=(route,route.Cursor,route.Cursor.TargetIndex,now);
   }else pendingTakeoffs.Remove(pawn.Handle);
   GraphArrival? arrival=awaitLanding||jumpTakeoff&&!route.Finished?null:route.Cursor.Observe(o.X,o.Y,o.Z,narrow?36:Config.WaypointRadius,Config.WaypointHeightTolerance,narrow?36:Config.WaypointRadius,pawn.MoveType==MoveType_t.MOVETYPE_LADDER,Accessible);
   if(arrival is {} reached){
    route.LastProgress=now;route.LastIssue=-100;
    if(route.Traversal[reached.Point].Movement=="jump"&&!route.Finished){var landing=route.Points[route.Cursor.TargetIndex];var direction=RouteJump.Direction(landing.X-o.X,landing.Y-o.Y);if(direction is {} aim&&StartJumpPulse(bot,true,aim.X,aim.Y,planned:true,marker:true))Console.WriteLine($"[ZRNavigation] ROUTE JUMP bot={bot.PlayerName}; takeoff={reached.Point+1}; next={route.Cursor.TargetIndex+1}; position={o}");}
    Console.WriteLine($"[ZRNavigation] AUTO {(reached.Backward?"REJOIN":"ARRIVED")} bot={bot.PlayerName}; point={reached.Point+1}; next={route.Stage+1}; completed={reached.Completed}");
   }
   // Use the existing 250 ms sample. Do not treat combat, freeze or intentional
   // holds as a failed exit. Navigation must physically revisit the fork.
   if(route.Cursor.TrialFork>=0&&route.Cursor.CheckTrial(now,o.X,o.Y,o.Z,
      pursuing||awaitLanding||route.WaitingAtPoint||(pawn.Flags&32)!=0||pawn.MoveType==MoveType_t.MOVETYPE_LADDER)){
    cornerInputs.Remove(pawn.Handle);recoveryMemory.Remove(pawn.Handle);
    route.GroundTarget=-1;route.LastIssue=-100;route.LastProgress=now;route.Hill=null;

    Console.WriteLine($"[ZRNavigation] TRY RETURN bot={bot.PlayerName}; fork={route.Cursor.TrialFork+1}; via={route.Cursor.TargetIndex+1}");
   }
   // A junction can select the locked leg during this same update.
   if(route.Cursor.RouteLocked){
    route.LastVisible=-100;route.HasEnemyPosition=false;
    if(pursuing){route.Pursuing=pursuing=false;resume=true;route.LastIssue=-100;}
   }
   route.SlowWalking=RouteSlow.Required(route.Graph,route.Cursor.LastReached,route.Cursor.TargetIndex,route.Finished,o.X,o.Y,o.Z);
   UpdateCrouchRoute(route,pawn,now);UpdateCornerSteering(route,pawn,now);
   if(route.Finished)route.LadderActive=false;
   if(!cornerInputs.ContainsKey(pawn.Handle)&&!crouchInputs.ContainsKey(pawn.Handle)&&!breakableInputs.ContainsKey(pawn.Handle)&&!jumpSequences.ContainsKey(pawn.Handle))CheckGroundRouteRecovery(route,pawn,now);
   UpdateSwimming(route,pawn,now,pursuing);UpdateBreakableAttack(route,pawn,now);
   if(route.Finished){CorrectZombieGoal(route,pawn,now,pursuing);continue;}
   CorrectZombieGoal(route,pawn,now,pursuing);
   // One native goal per leg, plus a refresh after native pursuit or a stalled leg.
   if(!cornerInputs.ContainsKey(pawn.Handle)&&!(crouchInputs.TryGetValue(pawn.Handle,out var crawl)&&crawl.Goal!=null)&&!breakableInputs.ContainsKey(pawn.Handle)&&!swimmingInputs.ContainsKey(pawn.Handle)&&!jumpSequences.ContainsKey(pawn.Handle)&&!route.LadderActive&&!pursuing&&(route.LastIssue<0||resume||now-route.LastProgress>=Config.WaypointTimeoutSeconds)){
    var goal=route.Points[route.Cursor.TargetIndex];InvokeMoveTo(pawn.Bot,goal.X,goal.Y,goal.Z,RouteType.Fastest);
    route.LastIssue=now;route.LastProgress=now;
    Console.WriteLine($"[ZRNavigation] AUTO MOVE bot={bot.PlayerName}; point={route.Stage+1}; resume={resume}; position={o}; target={goal}");
   }
  }
  foreach(var key in automaticRoutes.Keys.Where(k=>!live.Contains(k)).ToArray())automaticRoutes.Remove(key);
  foreach(var key in attackPointRuns.Keys.Where(k=>!live.Contains(k)).ToArray())attackPointRuns.Remove(key);
  foreach(var key in breakableInputs.Keys.Where(k=>!live.Contains(k)).ToArray()){breakableInputs.Remove(key);breakableLogTimes.Remove(key);}
  foreach(var key in swimmingInputs.Keys.Where(k=>!live.Contains(k)).ToArray()){swimmingInputs.Remove(key);swimmingLogTimes.Remove(key);}
 }
}
