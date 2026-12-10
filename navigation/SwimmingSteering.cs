namespace BotNav;
public readonly record struct SwimDirection(float X,float Y,float Up);
public static class SwimmingSteering {
 public static bool Active(float water,int oldLevel,bool frozen,bool walking)=>!frozen&&walking&&(oldLevel>=2||float.IsFinite(water)&&water>=.5f);
 public static SwimDirection Calculate(float dx,float dy,float dz){
  float length=MathF.Sqrt(dx*dx+dy*dy);float up=dz>24?1:dz< -48?-1:0;
  return length>=8?new(dx/length,dy/length,up):new(0,0,up);
 }
}
