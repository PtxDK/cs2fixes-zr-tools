using CounterStrikeSharp.API;
using CounterStrikeSharp.API.Core;
using System.Text.Json;

namespace Nvm.ZRTools;
public sealed partial class ZRTools {
 private sealed class CtCapture(ulong owner,string map){
  public readonly ulong Owner=owner;
  public readonly string Map=map;
  public int? StartTick;
  public bool Live;
  public readonly List<CtStep> Steps=new();
  public string? File;
  public bool Complete,Truncated;
 }
 private readonly Dictionary<ulong,CtCapture> captures=new();
 private readonly HashSet<ulong> ctReminded=new();
 private void ArmCtRecording(CCSPlayerController p){
  if(ctArmed||p.IsBot||p.SteamID==0)throw new InvalidOperationException("Stop CT playback before recording.");
  if(captures.TryGetValue(p.SteamID,out var run)&&!run.Complete)throw new InvalidOperationException("Already armed or recording. Use !zrctrecord status.");
  captures[p.SteamID]=new(p.SteamID,Server.MapName);
  p.PrintToChat(ChatText.Prefix+"Armed for next round. Stay human to record CT triggers.");
 }
 private void CtRecorderCommand(CCSPlayerController p,string op){
  EditSafe(p,()=>{
   captures.TryGetValue(p.SteamID,out var run);
   switch(op){
    case "start":ArmCtRecording(p);break;
    case "stop":
     if(run==null||run.Complete)throw new InvalidOperationException("No pending or active recording.");
     if(run.StartTick==null){captures.Remove(p.SteamID);p.PrintToChat(ChatText.Prefix+"CT recording cancelled.");}
     else FinishCapture(run,"manual stop");
     break;
    case "status":
     string state=run==null?"idle":run.Complete?"finished":run.StartTick==null?"armed for next round":"recording";
     p.PrintToChat(ChatText.Prefix+$"CT recorder {state}. Captured {run?.Steps.Count??0}, active map markers {CtSteps().Count}.");
     break;
    case "review":case "menu":
     if(api==null)throw new InvalidOperationException("Menu unavailable. Use !zrctrecord start, stop or status.");
     api.OpenMenu(CaptureMenu(p),p);break;
    default:throw new InvalidOperationException("Use !zrctrecord start, stop, status or review.");
   }
  });
 }
 private readonly HashSet<ulong> bindHintsShown=new();
 private bool WaypointAdmin(CCSPlayerController p)=>p.IsValid&&!p.IsBot&&p.SteamID!=0&&CanManage(p)&&
  CounterStrikeSharp.API.Modules.Admin.AdminManager.PlayerHasPermissions(p,"@css/generic");
 private void ShowWaypointBinds(CCSPlayerController p){
  if(!WaypointAdmin(p))return;
  p.PrintToChat(ChatText.Prefix+"Waypoint binds for your console (choose free keys). Type !zrbinds to repeat.");
  p.PrintToChat(ChatText.Prefix+"Red zombies: bind \"F7\" \"css_zr_zombie_waypoint\"");
  p.PrintToChat(ChatText.Prefix+"Blue humans: bind \"F8\" \"css_zr_human_waypoint\"");
  bindHintsShown.Add(p.SteamID);
 }
 private void RemindCtAdmins(){
  if(!ready||string.IsNullOrEmpty(Server.MapName))return;
  try{
   foreach(var p in Utilities.GetPlayers()){
    if(!p.IsValid||p.IsBot||!WaypointAdmin(p))continue;
    if(!bindHintsShown.Contains(p.SteamID))ShowWaypointBinds(p);
    if(ctReminded.Contains(p.SteamID)||CtSteps().Count!=0)continue;
    if(!captures.ContainsKey(p.SteamID))
     p.PrintToChat(ChatText.Prefix+"No CT markers. Use !zrctrecord start to record next round so bot tests trigger map events on time.");
    ctReminded.Add(p.SteamID);
   }
  }catch(Exception e){Console.WriteLine("[ZRCT] Reminder skipped: "+e.Message);}
 }
 // CounterStrikeSharp tracks subscribers by delegate equality. Capture a fresh
 // outputName per registration so every native callback stays rooted until unload.
 private void HookCtOutput(string cls,string outputName){
  HookEntityOutput(cls,outputName,(output,_,activator,caller,value,delay)=>
   CaptureOutput(output,outputName,activator,caller,value,delay),HookMode.Pre);
 }
 private void RegisterCtCapture(){
  foreach(var cmd in new[]{"css_zrbinds","css_zr_binds"})
   AddCommand(cmd,"Show private waypoint bind examples",(p,c)=>{
    if(p!=null)ShowWaypointBinds(p);
    else c.ReplyToCommand("[ZRTools] Player only. Waypoint binds available.");
   });
  foreach(var cmd in new[]{"css_zrctrecord","css_zr_ct_record"})
   AddCommand(cmd,"CT marker recorder [start|stop|status|review]",(p,c)=>{
    if(p==null){c.ReplyToCommand("[ZRCT] Player only. Use css_zr_ct_record_status for server status.");return;}
    CtRecorderCommand(p,c.ArgCount==1?"menu":c.ArgCount==2?c.GetArg(1).ToLowerInvariant():"help");
   });
  AddTimer(10f,RemindCtAdmins,CounterStrikeSharp.API.Modules.Timers.TimerFlags.REPEAT);
  AddCommand("css_zr_ct_record_status","Server console: inspect CT recording sessions",(p,c)=>{
   if(p!=null)return;
   c.ReplyToCommand($"[ZRCT] subscriptions={EntityOutputHooks.Count} recordings={captures.Count} active={captures.Values.Count(r=>r.StartTick!=null&&!r.Complete)}");
   foreach(var r in captures.Values)c.ReplyToCommand($"[ZRCT] map={r.Map} tick={r.StartTick} complete={r.Complete} markers={r.Steps.Count}");
  });
  int hooksBefore=EntityOutputHooks.Count;
  foreach(string cls in new[]{"trigger_once","trigger_multiple","trigger_teleport","trigger_push","trigger_hurt","trigger_gravity","trigger_traverse","trigger_catapult"}){
   HookCtOutput(cls,"OnStartTouch");
   if(cls is "trigger_once" or "trigger_multiple")HookCtOutput(cls,"OnTrigger");
  }
  foreach(string cls in new[]{"func_button","func_rot_button","momentary_rot_button"})
   HookCtOutput(cls,"OnPressed");
  Console.WriteLine($"[ZRCT] Distinct output subscriptions={EntityOutputHooks.Count-hooksBefore}");
  RegisterEventHandler<EventRoundStart>((e,i)=>{
   foreach(var run in captures.Values.ToArray()){
    if(run.Complete)continue;
    if(run.StartTick!=null){FinishCapture(run,"round reset");continue;}
    run.StartTick=Server.TickCount;
    CapturePlayer(run)?.PrintToChat(ChatText.Prefix+"CT recording started. Timing from round start.");
   }
   return HookResult.Continue;
  });
  RegisterEventHandler<EventRoundFreezeEnd>((e,i)=>{
   foreach(var run in captures.Values)if(run.StartTick!=null)run.Live=true;
   return HookResult.Continue;
  });
  RegisterEventHandler<EventItemPickup>((e,i)=>{
   if(captures.Count>0&&e.Userid is {IsValid:true,IsBot:false} p&&captures.TryGetValue(p.SteamID,out var run)&&run.Live&&!run.Complete)
    RecordCt(run,p,"PICKUP","item_pickup",e.Item,"pickup",0);
   return HookResult.Continue;
  });
  RegisterEventHandler<EventRoundEnd>((e,i)=>{
   foreach(var run in captures.Values.ToArray())if(run.StartTick!=null)FinishCapture(run,"round ended");
   return HookResult.Continue;
  },HookMode.Pre);
  RegisterEventHandler<EventPlayerDisconnect>((e,i)=>{
   if(e.Userid is {IsValid:true,IsBot:false} p&&captures.Remove(p.SteamID,out var run))FinishCapture(run,"disconnect");
   return HookResult.Continue;
  },HookMode.Pre);
  RegisterListener<Listeners.OnMapEnd>(CloseCaptures);
  RegisterListener<Listeners.OnMapStart>(_=>{captures.Clear();ctReminded.Clear();});
 }
 private void CloseCaptures(){
  foreach(var run in captures.Values.ToArray())FinishCapture(run,"map ended or plugin unloaded");
  captures.Clear();
 }
 private static CCSPlayerController? CapturePlayer(CtCapture run)=>Utilities.GetPlayers().FirstOrDefault(p=>p.IsValid&&!p.IsBot&&p.SteamID==run.Owner);
 private HookResult CaptureOutput(CEntityIOOutput output,string name,CEntityInstance? activator,CEntityInstance? caller,CVariant value,float delay){
  if(captures.Count==0||activator is not {IsValid:true}||caller is not {IsValid:true})return HookResult.Continue;
  if(activator.DesignerName!="player")return HookResult.Continue;
  var pawn=activator.As<CCSPlayerPawn>();
  if(pawn.Controller.Value is not {IsValid:true} controller)return HookResult.Continue;
  var p=controller.As<CCSPlayerController>();
  if(!p.IsBot&&captures.TryGetValue(p.SteamID,out var run)&&run.StartTick!=null&&!run.Complete&&p.PlayerPawn.Value?.Handle==pawn.Handle)
   RecordCt(run,p,name.Equals("OnPressed",StringComparison.OrdinalIgnoreCase)?"USE":"TOUCH",caller.DesignerName,caller.Entity?.Name??"",name,caller.Index);
  return HookResult.Continue;
 }
 private void RecordCt(CtCapture run,CCSPlayerController p,string action,string cls,string label,string output,uint id){
  if(p.TeamNum!=3||p.PlayerPawn.Value is not {IsValid:true,LifeState:0,AbsOrigin:{} o} pawn||run.StartTick is not int tick)return;
  float elapsed=Math.Max(0,Server.TickCount-tick)*Server.TickInterval;
  var step=new CtStep(o.X,o.Y,o.Z,pawn.EyeAngles.X,pawn.EyeAngles.Y,action,0,Arrival:elapsed,SourceClass:cls,SourceName:label,Output:output,SourceIndex:id);
  if(!step.Valid||run.Steps.TakeLast(12).Any(prev=>prev.DuplicateOf(step)))return;
  if(run.Steps.Count>=256){run.Truncated=true;FinishCapture(run,"256 marker limit");return;}
  run.Steps.Add(step);
  Console.WriteLine($"[ZRCT] recorded {run.Map} #{run.Steps.Count} {elapsed:F3}s {action} {cls} {output} entity={id}");
 }
 private void FinishCapture(CtCapture run,string reason){
  if(run.Complete||run.StartTick==null)return;
  run.Complete=true;
  try{
   if(run.Steps.Count>0){
    var folder=Path.Combine(Path.GetDirectoryName(CtFile())!,"recordings",run.Map);
    Directory.CreateDirectory(folder);
    string file=Path.Combine(folder,$"{DateTime.UtcNow:yyyyMMdd-HHmmss}-{Guid.NewGuid():N}.json");
    File.WriteAllText(file,JsonSerializer.Serialize(run.Steps,RouteJson));run.File=file;
   }
   Console.WriteLine($"[ZRCT] {reason} markers={run.Steps.Count} file={run.File}");
   CapturePlayer(run)?.PrintToChat(ChatText.Prefix+$"CT recording ended ({reason}), {run.Steps.Count} markers. Review in CT test markers.");
  }catch(Exception e){Console.WriteLine("[ZRCT] Save failed: "+e.Message);CapturePlayer(run)?.PrintToChat(ChatText.Error("CT recording save failed. Check server log."));}
 }
 private object CaptureMenu(CCSPlayerController p,bool confirm=false,int page=0){
  captures.TryGetValue(p.SteamID,out var run);
  var menu=api!.CreateMenuWithBack("CT recording","zr_tools",p);
  void Option(string title,Action<CCSPlayerController> action)=>api.AddMenuOption(menu,title,a=>EditSafe(a,()=>{
   captures.TryGetValue(a.SteamID,out var current);
   if(a.SteamID!=p.SteamID||current!=run||run!=null&&run.Map!=Server.MapName)throw new InvalidOperationException("Reopen the recorder.");
   action(a);
  }));
  void Show(CCSPlayerController a)=>api.OpenMenu(CaptureMenu(a),a);
  if(run==null||run.Complete){
   Option("Record me next round",ArmCtRecording);
  }else if(run.StartTick==null){
   Option("Cancel next round recording",a=>{if(run.StartTick==null)captures.Remove(a.SteamID);Show(a);});
  }else{
   Option($"Recording ({run.Steps.Count}) - stop and save",a=>{FinishCapture(run,"manual stop");Show(a);});
  }
  if(run is {Complete:true,Steps.Count:>0}){
   if(run.File!=null&&!run.Truncated){
    Option(confirm?"Confirm replacement of CT markers":$"Use {run.Steps.Count} recorded markers...",a=>{
     if(!confirm){api.OpenMenu(CaptureMenu(a,true),a);return;}
     if(ctArmed||ctActor!=null)throw new InvalidOperationException("Stop CT playback first.");
     if(File.Exists(CtFile()))File.Copy(CtFile(),run.File+"."+Guid.NewGuid().ToString("N")+".previous");
     SaveCt(a,run.Steps.ToList(),"Recorded CT markers activated.");
     captures.Remove(a.SteamID);
    });
   }
   if(page>0)Option("Previous markers",a=>api.OpenMenu(CaptureMenu(a,false,page-1),a));
   foreach(var s in run.Steps.Skip(page*5).Take(5))
    Option($"{s.Arrival:F2}s {s.Action} {(string.IsNullOrEmpty(s.SourceName)?s.SourceClass:s.SourceName)}",a=>a.PrintToChat(ChatText.Prefix+$"{s.SourceClass} {s.Output} at {s.X:F0} {s.Y:F0} {s.Z:F0}"));
   if(run.Steps.Count>(page+1)*5)Option("Next markers",a=>api.OpenMenu(CaptureMenu(a,false,page+1),a));
  }
  Option("Back to CT markers",a=>api.OpenMenu(CtMenu(a),a));
  return menu;
 }
}
