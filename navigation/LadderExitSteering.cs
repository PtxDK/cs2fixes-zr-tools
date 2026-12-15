namespace BotNav;
public static class LadderExitSteering {
 // Sampled by the existing route timer. Do not disturb bots already making progress.
 public sealed class TransferWatch {
  int node=-1;float since,x,y,z;
  public bool Stalled(int target,float now,float px,float py,float pz){
   if(target<0||target!=node||MathF.Abs(z-pz)>12||(px-x)*(px-x)+(py-y)*(py-y)>16*16){
    node=target;since=now;x=px;y=py;z=pz;return false;
   }
   return now-since>=.75f;
  }
 }
 public static bool AwaitLanding(bool walkTarget,bool guided,bool onLadder,bool walking,bool grounded)=>walkTarget&&(onLadder||guided&&(!walking||!grounded));
 public static bool CanDismount(float feet,float floor)=>feet>=floor-2&&feet<=floor+12;
 public static (float X,float Y) SideDirection(float dx,float dy,float faceYaw){float angle=(faceYaw+90)*MathF.PI/180,x=MathF.Cos(angle),y=MathF.Sin(angle);float side=dx*x+dy*y;return side<0?(-x,-y):(x,y);}
 public static bool OnExitSurface(bool walking,bool grounded,float feet,float floor,float travelled)=>walking&&grounded&&MathF.Abs(feet-floor)<=8&&travelled>=20;
 public static float Turn(float current,float desired,float seconds){
  float delta=(desired-current+540)%360-180;
  return current+Math.Clamp(delta,-240*Math.Clamp(seconds,0,.1f),240*Math.Clamp(seconds,0,.1f));
 }
}
