namespace Nvm.Routes;
public static class RouteWait {
 public static bool Arrived(GraphPoint point,float x,float y,float z,bool grounded)=>grounded&&Math.Pow(point.X-x,2)+Math.Pow(point.Y-y,2)<=24*24&&Math.Abs(point.Z-z)<=24;
 public static bool ExitNearby(GraphPoint next,float x,float y,float z)=>Math.Pow(next.X-x,2)+Math.Pow(next.Y-y,2)<=192*192&&Math.Abs(next.Z-z)<=18;
 public static bool Release(bool nearby,bool corridorClear,bool floorSupported)=>nearby&&corridorClear&&floorSupported;
 public static string Label(string movement)=>movement=="slow"?"SLOW":movement=="wait"?"WAIT":movement=="crouch"?"CROUTCH":"";
}
