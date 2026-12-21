using CounterStrikeSharp.API;
using CounterStrikeSharp.API.Core;
using CounterStrikeSharp.API.Modules.Cvars;

namespace Nvm.ZRTools;
public sealed partial class ZRTools {
 private sealed record TrialSettings(ulong Admin,bool? Auto,int Quota,string Mode,string Team,bool Join){
  public float Started=Server.CurrentTime;
  public float Next=Server.CurrentTime+4;
  public int Stage,Stable;
  public bool Armed;
  public int? HoldBefore;
 }
 private TrialSettings? trial;
 private static readonly int[] TrialCounts={4,12,22,31};
 private object TrialMenu(CCSPlayerController p){
  var menu=api!.CreateMenuWithBack("Bot test on current map","zr_tools",p);
  if(!CanManage(p))return menu;
  if(trial!=null){
   api.AddMenuOption(menu,"Stop test and restore settings",a=>{if(CanManage(a)&&trial!=null)StopCt();});
  }else api.AddMenuOption(menu,"Start: replace bots, 30 zombies + 1 CT",StartTrial);
  return menu;
 }
 private void StartTrial(CCSPlayerController? p){
  if((p!=null&&!CanManage(p))||trial!=null)return;
  void Warn(string message){if(p!=null)p.PrintToChat(ChatText.AdminPrefix+message);else Console.WriteLine("[ZRCT] "+message);}
  if((p!=null&&p.TeamNum!=1)||Utilities.GetPlayers().Any(a=>!a.IsBot&&a.TeamNum is 2 or 3)){Warn("Everyone must spectate before starting a bot test.");return;}
  if(ctArmed||captures.Values.Any(c=>!c.Complete)||spawningBot){Warn("Stop the current recording, playback or bot spawn first.");return;}
  if(CtSteps().Count==0||CurrentRoutePoints().Length==0){Warn("This map needs both CT markers and zombie waypoints.");return;}
  if(ConVar<int>.Find("bot_quota") is not {} quota||ConVar<string>.Find("bot_quota_mode") is not {} mode||
     ConVar<string>.Find("bot_join_team") is not {} team||ConVar<bool>.Find("bot_join_after_player") is not {} join){Warn("Bot settings unavailable.");return;}
  trial=new(p?.SteamID??0,autoBotsMapOverride,quota.Value,mode.Value,team.Value,join.Value);
  Console.WriteLine("[ZRCT] menu test preparing");
  bool automatic=autoBotsEnabled;
  // Do not kick bots and reset the round in the same frame. CS2 can
  // still process disconnected pawns during OnPreResetRound.
  autoBotsMapOverride=false;
  ApplyAutoBots(false,issueKick:false);
  if(!automatic){ResetManualBots();Server.ExecuteCommand("bot_quota 0");}
  Warn("Preparing 30 zombies and a protected CT. Stay in spectator.");
 }
 private void AdvanceTrial(){
  if(trial is not {} run)return;
  var players=Utilities.GetPlayers();
  var admin=players.FirstOrDefault(p=>!p.IsBot&&p.SteamID==run.Admin);
  if((run.Admin!=0&&(admin==null||admin.TeamNum!=1))||players.Any(p=>!p.IsBot&&p.TeamNum is 2 or 3)||autoBotsEnabled){StopCt();return;}
  float now=Server.CurrentTime;
  if(run.Armed&&ctActor!=null){
   if(ctIndex>=ctSteps.Count&&!ctAway&&ctWeapons==null&&(finish==null||finishTimes.Count>=30||now-ctDue>90))StopCt();
   return;
  }
  if(now-run.Started>90){admin?.PrintToChat(ChatText.AdminPrefix+"Test startup timed out.");StopCt();return;}
  if(run.Armed||now<run.Next)return;
  int expected=run.Stage==0?0:TrialCounts[run.Stage-1];
  if(players.Count(p=>p.IsBot)!=expected){run.Stable=0;return;}
  if(++run.Stable<2)return;
  run.Stable=0;
  // Require two stable roster samples before ANY round transition.
  if(CtWarmup()!=false){
   run.Next=now+3;run.Stable=0;
   Server.ExecuteCommand("mp_warmup_end");
   Console.WriteLine("[ZRCT] ending warmup during bot staging");
   return;
  }
  if(run.Stage<TrialCounts.Length){
   if(run.Stage==0){
    Server.ExecuteCommand("bot_join_after_player 0");
    Server.ExecuteCommand("bot_quota_mode normal");
    Server.ExecuteCommand("bot_join_team CT");
   }
   int count=TrialCounts[run.Stage++];
   Console.WriteLine($"[ZRCT] menu test quota {count}");
   Server.ExecuteCommand($"bot_quota {count}");
   run.Next=now+3;return;
  }
  run.Armed=true;ctArmed=true;ctStart=float.PositiveInfinity;
  admin?.PrintToChat(ChatText.AdminPrefix+"Test ready. Restarting this round.");
  Server.ExecuteCommand("mp_restartgame 1");
 }
 private void RestoreTrial(){
  if(trial is not {} run)return;
  trial=null;Console.WriteLine("[ZRCT] menu test restoring settings");
  Server.ExecuteCommand("bot_quota 0");
  ConVar<string>.Find("bot_quota_mode")!.Value=run.Mode;
  ConVar<string>.Find("bot_join_team")!.Value=run.Team;
  ConVar<bool>.Find("bot_join_after_player")!.Value=run.Join;
  autoBotsMapOverride=run.Auto;RefreshAutoBotsDefault();
  if(autoBotsEnabled)ReconcileAutoBots();else Server.ExecuteCommand($"bot_quota {run.Quota}");
  Utilities.GetPlayers().FirstOrDefault(p=>!p.IsBot&&p.SteamID==run.Admin)?.PrintToChat(ChatText.AdminPrefix+"Test stopped. Bot settings restored.");
 }
}
