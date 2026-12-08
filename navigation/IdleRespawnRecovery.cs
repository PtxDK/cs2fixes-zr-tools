using CounterStrikeSharp.API;
using CounterStrikeSharp.API.Core;
namespace BotNav;
public partial class BotNavPlugin {
 private readonly Dictionary<nint,IdleRespawnWatch> idleRespawnWatches=new();
 private void RegisterIdleRespawnRecovery(){
  RegisterListener<Listeners.OnMapStart>(_=>idleRespawnWatches.Clear());
  RegisterListener<Listeners.OnMapEnd>(()=>idleRespawnWatches.Clear());
  RegisterEventHandler<EventRoundStart>((e,i)=>{idleRespawnWatches.Clear();return HookResult.Continue;});
  AddTimer(.5f,()=>{
   var live=new HashSet<nint>();
   foreach(var controller in Utilities.GetPlayers().Where(p=>p.IsValid&&p.IsBot)){
    live.Add(controller.Handle);
    if(!idleRespawnWatches.TryGetValue(controller.Handle,out var watch))idleRespawnWatches[controller.Handle]=watch=new();
    var pawn=controller.PlayerPawn.Value;var o=pawn is {IsValid:true}?pawn.AbsOrigin:null;
    bool eligible=!automaticMapEnding&&!routeRunning&&Config.EnableAutomaticSavedRoutes&&controller.TeamNum==2&&pawn is {IsValid:true,LifeState:0}&&pawn.Bot!=null&&o!=null&&pawn.MoveType==MoveType_t.MOVETYPE_WALK&&(pawn.Flags&33)==1&&pawn.AbsVelocity.Length()<5&&MathF.Abs(pawn.Bot.ForwardSpeed)<.05f&&MathF.Abs(pawn.Bot.LeftSpeed)<.05f&&!jumpSequences.ContainsKey(pawn.Handle);
    if(eligible){
     eligible=automaticRoutes.TryGetValue(pawn!.Handle,out var route)&&!route.Finished&&!route.Pursuing&&!route.LadderActive&&Server.CurrentTime-route.LastDamage>2;
     // A climbing route needs ladder recovery, never a respawn loop at its base.
     if(eligible){
      var target=automaticRoutes[pawn!.Handle].Points[automaticRoutes[pawn.Handle].Cursor.TargetIndex];
      if(MathF.Abs(target.Z-o!.Z)>64)eligible=false;
      if(TryReadPathSnapshot(pawn.Bot!,out var path,out _)&&path.Nodes.Skip(Math.Max(1,path.Index)).Any(n=>IdleRespawnWatch.IsLadderSegment(n.Index,path.Length,n.Type,n.How)))eligible=false;
     }
    }
    if(watch.Observe(Server.CurrentTime,eligible,o?.X??0,o?.Y??0,o?.Z??0)&&controller.UserId is int id){
     Console.WriteLine($"[ZRNavigation] IDLE RESPAWN REQUEST bot={controller.PlayerName}; userid={id}; idle_seconds=10");
     Server.ExecuteCommand($"css_zr_bot_respawn {id}");
    }
   }
   foreach(var key in idleRespawnWatches.Keys.Where(k=>!live.Contains(k)).ToArray())idleRespawnWatches.Remove(key);
  },CounterStrikeSharp.API.Modules.Timers.TimerFlags.REPEAT);
 }
}
