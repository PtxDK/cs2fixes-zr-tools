namespace BotNav;
public static class LadderExitSteering {
 public static bool AwaitLanding(bool walkTarget,bool guided,bool onLadder,bool walking,bool grounded)=>walkTarget&&(onLadder||guided&&(!walking||!grounded));
 public static float Turn(float current,float desired,float seconds){
  float delta=(desired-current+540)%360-180;
  return current+Math.Clamp(delta,-240*Math.Clamp(seconds,0,.1f),240*Math.Clamp(seconds,0,.1f));
 }
}
