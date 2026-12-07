#nullable enable
namespace Nvm.Routes;
public readonly record struct PlacementPoint(float X,float Y,float Z){public bool Finite=>float.IsFinite(X)&&float.IsFinite(Y)&&float.IsFinite(Z);}
public readonly record struct PlacementSupport(bool Hit,bool Embedded,PlacementPoint Position,float NormalZ);
public readonly record struct PlacementResult(bool Success,PlacementPoint Position,int Probes,string Reason);
public static class RoutePlacementSearch {
 public const float Radius=16,MaxRise=32,MaxDrop=16,Margin=2;
 public static PlacementResult Find(PlacementPoint anchor,Func<PlacementPoint,bool> clear,Func<PlacementPoint,PlacementPoint,PlacementSupport> sweep,Func<PlacementPoint,bool> visible){
  if(!anchor.Finite)return new(false,anchor,0,"Invalid aim coordinates.");
  int probes=0;
  foreach(float radius in new[]{0f,8,Radius}){
   int count=radius==0?1:8;
   for(int direction=0;direction<count;direction++){
    float angle=direction*MathF.PI/4,x=anchor.X+radius*MathF.Cos(angle),y=anchor.Y+radius*MathF.Sin(angle);
    foreach(float lift in new[]{2f,4,8,12,16,24,MaxRise}){
     var start=new PlacementPoint(x,y,anchor.Z+lift);probes++;if(!clear(start))continue;
     var support=sweep(start,new(x,y,anchor.Z-MaxDrop));
     if(!support.Hit||support.Embedded||!support.Position.Finite||!float.IsFinite(support.NormalZ)||support.NormalZ<.5f||support.Position.Z<anchor.Z-MaxDrop-.05f||support.Position.Z>start.Z+.05f||Math.Abs(support.Position.X-x)>.05f||Math.Abs(support.Position.Y-y)>.05f)continue;
     var point=support.Position with{Z=support.Position.Z+Margin};probes++;
     if(point.Z>anchor.Z+MaxRise+Margin+.05f||!clear(point)||!visible(point))continue;
     return new(true,point,probes,"Standing hull supported and clear.");
    }
   }
  }
  return new(false,anchor,probes,"No clear, supported standing position close to the aimed surface.");
 }
}