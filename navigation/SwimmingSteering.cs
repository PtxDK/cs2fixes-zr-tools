namespace BotNav;
public readonly record struct SwimDirection(float X,float Y,float Up);
public static class SwimmingSteering {
 public static bool LowerLane(float above,float dx,float dy,float dz)=>
  above>=384&&dz is >=-320 and <=48&&dx*dx+dy*dy<=512*512;
 public static bool WaterApproach(float rise,float dx,float dy,float dz)=>
  rise>=96&&dz is >=-192 and <=12&&dx*dx+dy*dy<=960*960;
 public static bool Active(float water,int oldLevel,bool frozen,bool walking)=>!frozen&&walking&&(oldLevel>=2||float.IsFinite(water)&&water>=.5f);
 // Use a lower dive threshold only on a sustained, submerged descent.
 // Stop pressing down at the bottom, or when approaching a rise or ladder.
 public static SwimDirection Calculate(float dx,float dy,float dz,bool descending=false,bool grounded=false){
  float length=MathF.Sqrt(dx*dx+dy*dy);float up=dz>24?1:dz< -48?-1:0;
  if(descending&&dz< -10&&length>=48)up=grounded?0:-1;
  return length>=8?new(dx/length,dy/length,up):new(0,0,up);
 }
}
