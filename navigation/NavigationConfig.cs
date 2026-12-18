using CounterStrikeSharp.API.Core;
namespace BotNav;
public sealed class NavigationConfig : BasePluginConfig {
 public float RouteRejoinRadius {get;set;}=64;
 public float RouteNoProgressSeconds {get;set;}=8;
 public float RouteNoPathSeconds {get;set;}=3;
 public int RouteBacktrackPoints {get;set;}=8;
 public float RouteRecoveryRetrySeconds {get;set;}=12;
 public bool ForceBotRunning {get;set;}=true;
 public bool EnforceZombieForwardGoals {get;set;}=true;
 public float GoalCorrectionIntervalSeconds {get;set;}=1;
 public float PursuitMeleeDistance {get;set;}=96;
 public bool EnableAutomaticSavedRoutes {get;set;}=true;
 public bool EnableAutomaticJumpRecovery {get;set;}=true;
 public string AdminPermission {get;set;}="@css/slay";
 public float WaypointRadius {get;set;}=128;
 public float WaypointHeightTolerance {get;set;}=64;
 public float PursuitGraceSeconds {get;set;}=2;
 public float StuckSeconds {get;set;}=.9f;
 public float ProgressDistance {get;set;}=24;
 public float RecoveryCooldownSeconds {get;set;}=2.5f;
 public int RecoveryAttemptsBeforeRest {get;set;}=3;
 public float RecoveryRestSeconds {get;set;}=4;
 public float SideSpeed {get;set;}=140;
 public float ForwardSpeed {get;set;}=220;
 public float SideFirstSeconds {get;set;}=.18f;
 public float SideOppositeSeconds {get;set;}=.36f;
 public float SideReturnSeconds {get;set;}=.18f;
 public float PreJumpSeconds {get;set;}=.33f;
 public float JumpPressSeconds {get;set;}=.35f;
 public float ForwardAfterJumpSeconds {get;set;}=1;
 public float DuckAfterJumpSeconds {get;set;}=.9f;
 public float WaypointTimeoutSeconds {get;set;}=60;
 public float RouteTimeoutSeconds {get;set;}=600;
 public bool RemoveRouteBotOnFinish {get;set;}=true;
}
public partial class BotNavPlugin {
 public NavigationConfig Config {get;set;}=new();
 public void OnConfigParsed(NavigationConfig config){
  static bool In(float x,float low,float high)=>float.IsFinite(x)&&x>=low&&x<=high;
  if(!In(config.RouteRejoinRadius,16,128)||!In(config.RouteNoProgressSeconds,3,60)||!In(config.RouteNoPathSeconds,1,15)||config.RouteBacktrackPoints<1||config.RouteBacktrackPoints>64||!In(config.RouteRecoveryRetrySeconds,3,60)||!In(config.GoalCorrectionIntervalSeconds,.5f,5)||!In(config.PursuitMeleeDistance,48,192)||!In(config.WaypointRadius,32,512)||!In(config.WaypointHeightTolerance,16,128)||!In(config.PursuitGraceSeconds,0,5)||!In(config.StuckSeconds,.2f,10)||!In(config.ProgressDistance,4,128)||!In(config.RecoveryCooldownSeconds,1,30)||config.RecoveryAttemptsBeforeRest<1||config.RecoveryAttemptsBeforeRest>10||!In(config.RecoveryRestSeconds,0,60)||!In(config.SideSpeed,20,300)||!In(config.ForwardSpeed,20,300)||!In(config.SideFirstSeconds,.05f,1)||!In(config.SideOppositeSeconds,.05f,1)||!In(config.SideReturnSeconds,.05f,1)||!In(config.PreJumpSeconds,0,1)||!In(config.JumpPressSeconds,.05f,.5f)||!In(config.ForwardAfterJumpSeconds,.3f,2)||!In(config.DuckAfterJumpSeconds,.3f,2)||!In(config.WaypointTimeoutSeconds,10,600)||!In(config.RouteTimeoutSeconds,30,3600)||!config.AdminPermission.StartsWith("@css/"))throw new InvalidOperationException("Invalid ZR Tools Navigation configuration; see docs/zombie-bots.md.");
  Config=config;
 }
}
