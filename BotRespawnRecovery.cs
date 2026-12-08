using CounterStrikeSharp.API;
using CounterStrikeSharp.API.Core;
namespace Nvm.ZRTools;
public sealed partial class ZRTools {
 private readonly Dictionary<nint,(float Last,int Count)> botRespawnAttempts=new();
 private void RegisterBotRespawnRecovery(){
  RegisterListener<Listeners.OnMapStart>(_=>botRespawnAttempts.Clear());
  RegisterListener<Listeners.OnMapEnd>(()=>botRespawnAttempts.Clear());
  RegisterEventHandler<EventRoundStart>((e,i)=>{botRespawnAttempts.Clear();return HookResult.Continue;});
  // Internal navigation bridge. Only the server console can call it; never accept human targets.
  AddCommand("css_zr_bot_respawn","Internal guarded bot-only idle recovery",(p,c)=>{
   if(p!=null)return;
   if(!ready||awaitingInitialInfection||c.ArgCount!=2||!int.TryParse(c.GetArg(1),out int id))return;
   var bot=Utilities.GetPlayers().FirstOrDefault(b=>b.IsValid&&b.IsBot&&b.UserId==id&&b.TeamNum==2&&b.PlayerPawn.Value is {IsValid:true,LifeState:0});
   if(bot==null)return;
   if(botRespawnAttempts.TryGetValue(bot.Handle,out var prior)&&(Server.CurrentTime-prior.Last<60||prior.Count>=2))return;
   botRespawnAttempts[bot.Handle]=(Server.CurrentTime,prior.Count+1);
   Console.WriteLine($"[ZRBotRespawn] RECOVER bot={bot.PlayerName}; userid={id}; attempt={prior.Count+1}; position={bot.PlayerPawn.Value!.AbsOrigin}");
   // Direct Respawn has no suicide/death step. The existing scoped guard also covers synchronous ZR spawn infection.
   debugWinGuard.Run(()=>bot.Respawn());
  });
 }
}
