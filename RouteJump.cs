using Nvm.ZRTools;
namespace Nvm.Routes;
// Jump points are takeoff positions. Their outgoing graph edge supplies the travel direction.
public static class RouteJump {
 public const float RunUpSeconds=.3f;
 public static bool AtTakeoff(float dx,float dy,float dz)=>dx*dx+dy*dy<=8*8&&Math.Abs(dz)<=24;
 public static bool ShortChain(GraphPoint start,GraphPoint end)=>start.Movement=="jump"&&end.Movement=="jump"&&
  Math.Abs(start.Z-end.Z)<=20&&Math.Pow(start.X-end.X,2)+Math.Pow(start.Y-end.Y,2)<=192*192;
 public const float BoxDuckDelay=.03f;
 public static bool RaisedCrouch(float dz)=>dz>18&&dz<=68;
 // Once forward progress is made, keep the landing as the goal. The normal
 // obstacle controller can jump again there without returning to takeoff.
 public static bool RetryFromStart(float dx,float dy,float dz,float headingX,float headingY)=>
  dz>=-48&&dx*dx+dy*dy<=64*64&&dx*headingX+dy*headingY<24;
 public static bool FailedRaisedLanding(float targetZ,float actualZ,bool grounded)=>grounded&&targetZ-actualZ>18;
 public static bool DuckDuring(float now,float jumpAt,float until,float delay)=>now>=jumpAt+delay&&now<until;
 public static string EditorNext(string state,bool attackAvailable=false)=>state switch{
  "jump" when attackAvailable=>"attack","attack"=>"slow",
  "lock"=>"try","try"=>"branch","branch"=>"new","new"=>"walk",_=>Toggle(state)
 };
 public static bool StartsBranch(string state)=>state is "try" or "branch";
 // An X creates a normal independent start. BRANCH alone retains the source action.
 public static string SavedMovement(string state,string original)=>state switch{"new"=>"walk","branch"=>original,_=>state};
 public static string ActionLabel(string state)=>state switch{"branch"=>"BRANCH",_=>""};
 public static string Toggle(string movement)=>movement=="jump"?"slow":movement=="slow"?"wait":movement=="wait"?"stack":movement=="stack"?"ride":movement=="ride"?"crouch":movement=="crouch"?"lock":movement=="lock"?"try":movement=="try"?"walk":"jump";
 public static bool UseCrouch(bool overhead,int cycle)=>overhead||(cycle&1)!=0;
 public static bool CanReach(float dx,float dy,float dz,bool grounded)=>grounded&&dx*dx+dy*dy<=28*28&&MathF.Abs(dz)<=24;
 public static (float X,float Y)? Direction(float dx,float dy){float length=MathF.Sqrt(dx*dx+dy*dy);return float.IsFinite(length)&&length>=8?(dx/length,dy/length):null;}
 public static bool HoldForward(float now,float minimumUntil,float maximumUntil,bool airborne)=>now<minimumUntil||airborne&&now<maximumUntil;
}
