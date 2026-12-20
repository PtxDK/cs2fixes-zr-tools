using CounterStrikeSharp.API;
using CounterStrikeSharp.API.Modules.Cvars;
using CounterStrikeSharp.API.Core;
using CounterStrikeSharp.API.Modules.Utils;
using CounterStrikeSharp.API.Modules.Timers;
using System.Text.Json;
using System.Globalization;
namespace Nvm.ZRTools;
public sealed partial class ZRTools {
 private string ctMap="";
 private List<CtStep> ctSteps=new();
 private string CtFile()=>Path.Combine(Path.GetDirectoryName(RouteDraftPath(Server.MapName))!,"..","ct-tests",Server.MapName+".json");
 private List<CtStep> CtSteps(){
  if(ctMap!=Server.MapName){
   string path=CtFile();
   var data=File.Exists(path)?JsonSerializer.Deserialize<List<CtStep>>(File.ReadAllText(path),RouteJson)??throw new InvalidOperationException("Empty CT file."):new();
   if(data.Count>256||data.Any(s=>!s.Valid))throw new InvalidOperationException("Invalid CT test markers.");
   ctSteps=data;ctMap=Server.MapName;
  }
  return ctSteps;
 }
 private void SaveCt(CCSPlayerController? p,List<CtStep> data,string text){
  if(ctArmed||ctActor!=null)throw new InvalidOperationException("Stop the CT test before editing.");
  if(data.Count>256||data.Any(s=>!s.Valid))throw new InvalidOperationException("Invalid CT step or marker limit reached.");
  string path=CtFile();Directory.CreateDirectory(Path.GetDirectoryName(path)!);
  File.WriteAllText(path+".tmp",JsonSerializer.Serialize(data,RouteJson));File.Move(path+".tmp",path,true);ctSteps=data;ctMap=Server.MapName;
  if(p!=null)routeViewers.Add(p.SteamID);
  routeMarkersDirty=true;UpdateRouteMarkers();p?.PrintToChat(ChatText.Prefix+text);
 }
 private TraceResult? CtButton(RouteAimView v){
  var hit=Trace.TraceShape(v.Eye,v.Angles,v.Pawn,placementCollision);
  return hit.DidHit()&&!hit.IsAllSolid&&Nvm.Routes.RouteAttack.Button(TraceEntity(hit))?hit:null;
 }
 private CtStep PlaceCtButton(RouteAimView v,TraceResult hit){
  var target=hit.EndPos;
  float dx=v.Eye.X-target.X,dy=v.Eye.Y-target.Y;
  float length=MathF.Max(1,MathF.Sqrt(dx*dx+dy*dy));
  foreach(var offset in new[]{(dx/length* MathF.Min(length,46),dy/length*MathF.Min(length,46)),(hit.Normal.X*44,hit.Normal.Y*44),(dx/length*32,dy/length*32)}){
   float x=target.X+offset.Item1,y=target.Y+offset.Item2;
   var floor=Trace.TraceEndShape(new Vector(x,y,target.Z+12),new Vector(x,y,target.Z-112),v.Pawn,placementCollision);
   if(!floor.DidHit()||floor.IsAllSolid||floor.Normal.Z<.55f||TraceEntity(floor)=="player")continue;
   var pos=new Vector(x,y,floor.EndPos.Z+2);
   var fit=Trace.TraceHullShape(pos,new Vector(x,y,pos.Z+1),new Vector(-16,-16,0),new Vector(16,16,70),v.Pawn,placementCollision);
   if(fit.IsAllSolid||fit.DidHit())continue;
   var eye=new Vector(x,y,pos.Z+64);
   if((target-eye).Length()>72)continue;
   var aim=Trace.TraceEndShape(eye,target+(target-eye)*.05f,v.Pawn,placementCollision);
   if(!aim.HitEntity().IsValid||aim.HitEntity().Handle!=hit.HitEntity().Handle)continue;
   return CtStep.Button(x,y,pos.Z,target.X,target.Y,target.Z);
  }
  throw new InvalidOperationException("No clear CT standing spot near the lever. Stand within reach and use Record USE here.");
 }
 private int CtPick(RouteAimView v,List<CtStep> data){
  var hit=MarkerSight(v);
  float limit=8192;
  if(hit.DidHit())limit=MathF.Min(limit,(hit.EndPos-v.Eye).Length()+12);
  float yaw=v.Angles.Y*MathF.PI/180,pitch=v.Angles.X*MathF.PI/180;
  var candidates=data.SelectMany(s=>new[]{new Nvm.Routes.PlacementPoint(s.X,s.Y,s.Z+10),new Nvm.Routes.PlacementPoint(s.X,s.Y,s.Z+36)}).ToArray();
  int hitIndex=Nvm.Routes.RoutePointAim.Pick(new(v.Eye.X,v.Eye.Y,v.Eye.Z),new(MathF.Cos(pitch)*MathF.Cos(yaw),MathF.Cos(pitch)*MathF.Sin(yaw),-MathF.Sin(pitch)),candidates,limit,22);
  if(hitIndex>=0)return hitIndex/2;
  if(!hit.DidHit()||hit.IsAllSolid)return -1;
  // A steep view can miss the label even when aimed at the marker's feet.
  var floor=hit.EndPos;
  return data.FindIndex(s=>Math.Pow(s.X-floor.X,2)+Math.Pow(s.Y-floor.Y,2)+Math.Pow(s.Z-floor.Z,2)<=22*22);
 }
 private void EditCt(CCSPlayerController p,string op,float delay=0)=>EditSafe(p,()=>{
  var data=CtSteps().ToList();var v=GetRouteAimView(p);int i=CtPick(v,data);
  if(op!="here"&&CtButton(v) is {} button){
   var end=button.EndPos;
   i=data.FindIndex(s=>s.MatchesButton(end.X,end.Y,end.Z));
   if(i<0&&op=="cycle"){
    data.Add(PlaceCtButton(v,button));
    SaveCt(p,data,$"CT #{data.Count} USE facing button. Click the button again to cycle.");return;
   }
  }
  if(op=="here"){
   if(p.PlayerPawn.Value is not {IsValid:true,LifeState:0,AbsOrigin:{} pos} pawn||pawn.Handle!=v.Pawn.Handle)throw new InvalidOperationException("Stand at the button and face it while alive.");
   data.Add(new(pos.X,pos.Y,pos.Z,v.Angles.X,v.Angles.Y,"USE",0));i=data.Count-1;
  }else if(i<0){
   if(op!="cycle")throw new InvalidOperationException("Aim at a CT marker.");
   var at=FitRoutePoint(v,AimFloor(v));data.Add(new(at.X,at.Y,at.Z,0,v.Angles.Y,"TOUCH",0));i=data.Count-1;
  }else if(op=="delete"){data.RemoveAt(i);SaveCt(p,data,$"Removed CT #{i+1}. Following steps renumbered.");return;}
  else if(op=="cycle")data[i]=data[i] with{Action=CtStep.Next(data[i].Action)};
  else data[i]=data[i] with{Delay=op=="delay"?delay:Math.Clamp(data[i].Delay+delay,0,600)};
  SaveCt(p,data,$"CT #{i+1} {data[i].Action} +{data[i].Delay:0.##}s");
 });
 private object CtMenu(CCSPlayerController p){
  var menu=api!.CreateMenuWithBack("CT Marker Editor","zr_tools",p);
  api.AddMenuOption(menu,"Record CT triggers / review",a=>{if(CanManage(a))api.OpenMenu(CaptureMenu(a),a);});
  api.AddMenuOption(menu,"Saved recordings...",a=>EditSafe(a,()=>api.OpenMenu(SavedCtMenu(a),a)));
  api.AddMenuOption(menu,"Edit active markers...",a=>EditSafe(a,()=>api.OpenMenu(CtListMenu(a,null,0),a)));
  api.AddMenuOption(menu,"Place / cycle human waypoint",a=>{DeleteOrEditCt(a);api.OpenMenu(CtMenu(a),a);});
  void Item(string title,string op,float delta=0)=>api.AddMenuOption(menu,title,a=>{EditCt(a,op,delta);api.OpenMenu(CtMenu(a),a);});
  Item("Add 1 second before aimed step","add",1);Item("Remove 1 second","add",-1);Item("Add 0.1 seconds","add",.1f);
  Item("Delete aimed CT marker","delete");
  api.AddMenuOption(menu,"Show / hide active markers",a=>{if(CanManage(a))ToggleRouteMarkers(a);});
  return menu;
 }
 private void DrawCtMarkers(){
  try{
   var steps=CtSteps();
   for(int i=0;i<steps.Count;i++){
    if(CreateCtLabel(steps[i],i) is {} label)routePointLabels.Add(label);
   }
  }catch(Exception e){Console.WriteLine("[ZRCT] "+e.Message);}
 }
 private const string CtKey="Nvm.ZRTools.CTActor";
 private CCSPlayerController? ctActor;
 private bool ctArmed,ctUse;
 private int ctIndex;
 private float ctSample,ctPickupAt;
 private HashSet<uint>? ctWeapons;
 private static HashSet<uint> CtInventory(CCSPlayerPawn pawn)=>pawn.WeaponServices?.MyWeapons.Select(w=>w.Raw).ToHashSet()??new();
 private void SampleCtRun(float now){
  if(now<ctSample)return;
  ctSample=now+.5f;
  foreach(var z in Utilities.GetPlayers()){
   if(!z.IsBot||z.TeamNum!=2||z.PlayerPawn.Value is not {IsValid:true,LifeState:0,AbsOrigin:{} o} pawn)continue;
   var v=pawn.AbsVelocity;
   Console.WriteLine(FormattableString.Invariant($"[ZRCT] Z {now-ctStart:F2} {z.UserId} {o.X:F1} {o.Y:F1} {o.Z:F1} {MathF.Sqrt(v.X*v.X+v.Y*v.Y):F1}"));
  }
 }
 private float ctStart,ctDue,ctRelease;
 private bool IsCtActor(CCSPlayerController p)=>ctActor is {IsValid:true}&&p.IsBot&&ctActor.Handle==p.Handle;
 private Vector? ctHome;
 private bool ctRestoreSight,ctAway;
 private float ctLeaveAt;
 private Vector? ctParking;
 private MoveType_t ctMove,ctActualMove;
 private nint ctParkedPawn;
 private bool ctGravityDisabled,ctActualDisabled;
 private static Vector ParkingLocation(List<CtStep> steps){
  // Stay within engine coordinates and choose the high corner farthest from the recorded play area.
  return new[]{new Vector(14000,14000,14000),new Vector(-14000,14000,14000),new Vector(-14000,-14000,14000),new Vector(14000,-14000,14000)}
   .MaxBy(pos=>steps.Min(s=>(pos-new Vector(s.X,s.Y,s.Z)).Length()))!;
 }
 private void RestoreCtMovement(CCSPlayerPawn pawn){
  if(ctParkedPawn!=pawn.Handle)return;
  pawn.GravityDisabled=ctGravityDisabled;pawn.GravityActuallyDisabled=ctActualDisabled;
  pawn.MoveType=ctMove;pawn.ActualMoveType=ctActualMove;
  Utilities.SetStateChanged(pawn,"CBaseEntity","m_MoveType");
  ctParkedPawn=0;
 }
 private void ParkCt(CCSPlayerPawn pawn,float now){
  if(ctParking==null||ctParkedPawn==pawn.Handle)return;
  ctUse=false;
  CtInput(pawn,true,false);
  ctMove=pawn.MoveType;ctActualMove=pawn.ActualMoveType;ctParkedPawn=pawn.Handle;
  ctGravityDisabled=pawn.GravityDisabled;ctActualDisabled=pawn.GravityActuallyDisabled;
  pawn.GravityDisabled=true;pawn.GravityActuallyDisabled=true;
  pawn.MoveType=MoveType_t.MOVETYPE_NONE;pawn.ActualMoveType=MoveType_t.MOVETYPE_NONE;
  Utilities.SetStateChanged(pawn,"CBaseEntity","m_MoveType");
  pawn.Teleport(ctParking,new QAngle(0,0,0),new Vector(0,0,0));
  Console.WriteLine($"[ZRCT] parked after #{ctIndex} elapsed={now-ctStart:F2}s");
  ctAway=false;
 }
 private void StopCt(){
  if(ctRestoreSight&&ConVar<bool>.Find("bot_ignore_players") is {} sight)sight.Value=false;
  ctRestoreSight=false;ctAway=false;
  if(ctActor is {IsValid:true}&&ctActor.PlayerPawn.Value is {IsValid:true} parked&&ctParkedPawn==parked.Handle){
   RestoreCtMovement(parked);
   if(parked.LifeState==0&&ctHome!=null)parked.Teleport(ctHome,new QAngle(0,0,0),new Vector(0,0,0));
  }
  ctParkedPawn=0;ctHome=null;ctParking=null;
  ctArmed=false;AppDomain.CurrentDomain.SetData(CtKey,null);
  if(ctActor is {IsValid:true}&&ctActor.PlayerPawn.Value is {IsValid:true} pawn)CtInput(pawn,false,false);
  ctActor=null;ctUse=false;ctWeapons=null;ctSample=0;
 }
 private static void CtInput(CCSPlayerPawn pawn,bool hold,bool use){
  if(pawn.Bot is not {} bot||pawn.MovementServices is not {} m)return;
  ulong mask=hold?1UL|2|4|8|16|32|512|1024|2048:32UL,pressed=use?32UL:0;
  if(hold){bot.ForwardSpeed=bot.LeftSpeed=0;m.CmdForwardMove=m.CmdLeftMove=0;}
  bot.ButtonFlags=(bot.ButtonFlags&~mask)|pressed;m.QueuedButtonDownMask=(m.QueuedButtonDownMask&~mask)|pressed;m.QueuedButtonChangeMask|=mask;
 }
 private void RunCt(){
  if(!ctArmed)return;
  float now=Server.CurrentTime;
  if(ctActor==null){
   if(now-ctStart>8||!awaitingInitialInfection){Console.WriteLine("[ZRCT] ABORT no live CT bot before infection");StopCt();return;}
   ctActor=Utilities.GetPlayers().FirstOrDefault(p=>p.IsValid&&p.IsBot&&p.TeamNum==3&&p.PlayerPawn.Value is {IsValid:true,LifeState:0});
   if(ctActor==null)return;
   AppDomain.CurrentDomain.SetData(CtKey,ctActor.Handle);
   var pos=ctActor.PlayerPawn.Value!.AbsOrigin!;
   ctHome=new Vector(pos.X,pos.Y,pos.Z);
   // No human participants are allowed during CT playback. Restore on every exit.
   if(ConVar<bool>.Find("bot_ignore_players") is {} sight&&!sight.Value){
    sight.Value=true;ctRestoreSight=true;
   }
   ctParking=ParkingLocation(ctSteps);
   ctDue=ctSteps[0].Due(ctStart,now,pos.X,pos.Y,pos.Z);
   Console.WriteLine($"[ZRCT] actor={ctActor.UserId} map={ctMap} steps={ctSteps.Count}");
  }
  if(!ctActor.IsValid||ctActor.TeamNum!=3||ctActor.PlayerPawn.Value is not {IsValid:true,LifeState:0} pawn){Console.WriteLine("[ZRCT] ABORT actor lost");StopCt();return;}
  SampleCtRun(now);
  if(ctWeapons!=null){
   if(CtInventory(pawn).Except(ctWeapons).Any()){
    Console.WriteLine($"[ZRCT] weapon acquired at #{ctIndex}");ctWeapons=null;
   }else if(now-ctPickupAt<3)return;
   else{Console.WriteLine($"[ZRCT] HOLD no weapon acquired at #{ctIndex}");ctDue=float.PositiveInfinity;ctWeapons=null;}
  }
  if(ctAway){
   if(now<ctLeaveAt)return;
   ParkCt(pawn,now);
  }else if(ctIndex>0&&ctParkedPawn!=pawn.Handle){
   ParkCt(pawn,now);
  }else if(ctParkedPawn==pawn.Handle&&ctParking!=null&&pawn.AbsOrigin is {} posNow&&(posNow-ctParking).Length()>1024){
   Console.WriteLine($"[ZRCT] ABORT parking interrupted by map at {posNow} expected {ctParking} move={pawn.MoveType} elapsed={now-ctStart}");StopCt();return;
  }
  // Keep small physics drift inside the isolated parking volume. Never chase
  // a map teleport back and forth between the play area and parking.
  if(ctParkedPawn==pawn.Handle&&ctParking!=null&&pawn.AbsOrigin is {} idle&&(idle-ctParking).Length()>48)
   pawn.Teleport(ctParking,null,new Vector(0,0,0));
  if(ctIndex>=ctSteps.Count||now<ctDue)return;
  var s=ctSteps[ctIndex];
  if(s.Action=="HOLD"){Console.WriteLine($"[ZRCT] HOLD before #{ctIndex+1}; no teleport or finish credit");ctDue=float.PositiveInfinity;return;}
  var at=new Vector(s.X,s.Y,s.Z);
  var fit=Trace.TraceHullShape(new Vector(s.X,s.Y,s.Z+2),new Vector(s.X,s.Y,s.Z+3),new Vector(-16,-16,0),new Vector(16,16,70),pawn,placementCollision);
  var floor=Trace.TraceHullShape(at+new Vector(0,0,6),at-new Vector(0,0,18),new Vector(-6,-6,0),new Vector(6,6,2),pawn,placementCollision);
  bool supported=floor.DidHit()&&!floor.IsAllSolid&&floor.Normal.Z>=.55f;
  // A recorded touch can occur partway through a jump. Require a clear, short
  // forward landing and keep the original touch coordinates, never skip a step.
  if(!supported&&s.Action=="TOUCH"&&s.Arrival.HasValue&&(s.SourceClass is "trigger_once" or "trigger_multiple")){
   float yaw=s.Yaw*MathF.PI/180;
   var ahead=at+new Vector(MathF.Cos(yaw)*48,MathF.Sin(yaw)*48,0);
   var reach=Trace.TraceHullShape(at+new Vector(0,0,2),ahead+new Vector(0,0,2),new Vector(-8,-8,0),new Vector(8,8,36),pawn,placementCollision);
   var land=Trace.TraceHullShape(ahead+new Vector(0,0,2),ahead-new Vector(0,0,96),new Vector(-6,-6,0),new Vector(6,6,2),pawn,placementCollision);
   supported=!reach.IsAllSolid&&!reach.DidHit()&&land.DidHit()&&!land.IsAllSolid&&land.Normal.Z>=.55f;
  }
  if(fit.IsAllSolid||fit.DidHit()||!supported){
   if(now-ctDue>20){Console.WriteLine($"[ZRCT] HOLD blocked marker #{ctIndex+1} solid={fit.IsAllSolid} obstructed={fit.DidHit()} supported={supported}");ctDue=float.PositiveInfinity;}return;
  }
  if(s.Action=="PICKUP"){ctWeapons=CtInventory(pawn);ctPickupAt=now;}
  if(ctParkedPawn==pawn.Handle)Console.WriteLine($"[ZRCT] leaving parking at {pawn.AbsOrigin}");
  RestoreCtMovement(pawn);
  pawn.Teleport(at,new QAngle(s.Pitch,s.Yaw,0),new Vector(0,0,0));
  ctAway=true;ctLeaveAt=now+(s.Action=="TOUCH"?.08f:.19f);
  ctUse=s.Action is "USE" or "PICKUP";ctRelease=now+.15f;
  ctIndex++;
  Console.WriteLine($"[ZRCT] requested #{ctIndex} {s.Action} elapsed={now-ctStart:F2}s lateness={now-ctDue:F2}s");
  if(ctIndex<ctSteps.Count)ctDue=ctSteps[ctIndex].Due(ctStart,now,s.X,s.Y,s.Z);
 }
 private void RegisterCt(){
  RegisterCtCapture();
  AddCommand("css_zr_ct_delay","Set delay before aimed CT marker (seconds)",(p,c)=>{
   if(p!=null&&c.ArgCount==2&&float.TryParse(c.GetArg(1),NumberStyles.Float,CultureInfo.InvariantCulture,out float d)&&d is >=0 and <=600)EditCt(p,"delay",d);
   else c.ReplyToCommand("Usage: css_zr_ct_delay 0..600");
  });
  AddCommand("css_zr_ct_test","Console: arm next round, status or stop",(p,c)=>{
   if(p!=null)return;
   string op=c.ArgCount==2?c.GetArg(1):"status";
   if(op=="stop"){StopCt();c.ReplyToCommand("[ZRCT] stopped");return;}
   if(op=="arm"){
    if(!ready||ctArmed||CtSteps().Count==0||autoBotsEnabled||Utilities.GetPlayers().Any(x=>!x.IsBot&&x.TeamNum is 2 or 3)){c.ReplyToCommand("[ZRCT] need ready server, markers, auto bots off and no playing humans");return;}
    ctArmed=true;ctStart=float.PositiveInfinity;
   }
   c.ReplyToCommand($"[ZRCT] armed={ctArmed} actor={ctActor?.UserId} requested={ctIndex} markers={CtSteps().Count}");
  });
  RegisterListener<Listeners.OnMapStart>(_=>{StopCt();ctMap="";});
  RegisterListener<Listeners.OnMapEnd>(StopCt);
  RegisterEventHandler<EventRoundStart>((e,i)=>{if(ctArmed){if(ctActor!=null)StopCt();else{ctStart=Server.CurrentTime;ctIndex=0;}}return HookResult.Continue;});
  RegisterEventHandler<EventRoundEnd>((e,i)=>{if(ctArmed&&float.IsFinite(ctStart)){Console.WriteLine($"[ZRCT] END elapsed={Server.CurrentTime-ctStart:F2}s requested={ctIndex}; outcome unscored");StopCt();}return HookResult.Continue;});
  RegisterListener<Listeners.OnEntityTakeDamagePre>((entity,info)=>{
   if(ctActor is {IsValid:true}&&ctActor.PlayerPawn.Value is {IsValid:true} actor&&entity.Handle==actor.Handle){info.Damage=0;return HookResult.Handled;}
   return HookResult.Continue;
  });
  AddTimer(.1f,()=>{if(!ctArmed||!float.IsFinite(ctStart))return;
   if(Utilities.GetPlayers().Any(x=>!x.IsBot&&x.TeamNum is 2 or 3)){StopCt();return;}
   RunCt();
  },TimerFlags.REPEAT);
  RegisterListener<Listeners.OnTick>(()=>{
   if(ctActor is not {IsValid:true}||ctActor.PlayerPawn.Value is not {IsValid:true,LifeState:0} pawn)return;
   if(ctUse&&Server.CurrentTime>=ctRelease)ctUse=false;
   CtInput(pawn,true,ctUse);
   if(ctParkedPawn==pawn.Handle){
    var velocity=pawn.AbsVelocity;velocity.X=velocity.Y=velocity.Z=0;
   }
   if(ctAway&&ctIndex>0&&pawn.Bot is {} bot){
    var s=ctSteps[ctIndex-1];bot.LookYaw=pawn.EyeAngles.Y=pawn.V_angle.Y=s.Yaw;bot.LookPitch=pawn.EyeAngles.X=pawn.V_angle.X=s.Pitch;
   }
  });
 }
}
