namespace Nvm.Routes;
public static class RouteWait {
 public static bool Platform(string? kind)=>kind is "func_tracktrain" or "func_movelinear" or "func_door" or "func_rotating" or "func_physbox";
 public static bool Arrived(GraphPoint point,float x,float y,float z,bool grounded)=>grounded&&Math.Pow(point.X-x,2)+Math.Pow(point.Y-y,2)<=24*24&&Math.Abs(point.Z-z)<=24;
 public static bool ExitNearby(GraphPoint next,float x,float y,float z)=>Math.Pow(next.X-x,2)+Math.Pow(next.Y-y,2)<=192*192&&Math.Abs(next.Z-z)<=18;
 public static bool Release(bool nearby,bool corridorClear,bool floorSupported)=>nearby&&corridorClear&&floorSupported;
 public static string Label(string movement)=>movement=="try"?"TRY":movement=="jump"?"JUMP":movement=="lock"?"LOCK":movement=="ride"?"RIDE":movement=="slow"?"SLOW":movement=="stack"?"STACK":movement=="wait"?"WAIT":movement=="crouch"?"CROUTCH":"";
}

public sealed class StackWindows {
 private readonly Dictionary<(float X,float Y,float Z,int Node),float> deadlines=new();
 public float Join(GraphPoint point,int node,float now){
  var key=(point.X,point.Y,point.Z,node);
  if(!deadlines.TryGetValue(key,out float until)||now>=until)
   deadlines[key]=until=now+20;
  return until;
 }
 public void Clear()=>deadlines.Clear();
}
