using Nvm.ZRTools;
namespace Nvm.Routes;
// Jump points are takeoff positions. Their outgoing graph edge supplies the travel direction.
public static class RouteJump {
 public const float RunUpSeconds=.3f;
 public const float BoxDuckDelay=.03f;
 public static bool RaisedCrouch(float dz)=>dz>18&&dz<=68;
 public static bool FailedRaisedLanding(float targetZ,float actualZ,bool grounded)=>grounded&&targetZ-actualZ>18;
 public static bool DuckDuring(float now,float jumpAt,float until,float delay)=>now>=jumpAt+delay&&now<until;
 public static string Toggle(string movement)=>movement=="jump"?"slow":movement=="slow"?"wait":movement=="wait"?"stack":movement=="stack"?"ride":movement=="ride"?"crouch":movement=="crouch"?"lock":movement=="lock"?"walk":"jump";
 public static bool UseCrouch(bool overhead,int cycle)=>overhead||(cycle&1)!=0;
 public static bool CanReach(float dx,float dy,float dz,bool grounded)=>grounded&&dx*dx+dy*dy<=28*28&&MathF.Abs(dz)<=24;
 public static (float X,float Y)? Direction(float dx,float dy){float length=MathF.Sqrt(dx*dx+dy*dy);return float.IsFinite(length)&&length>=8?(dx/length,dy/length):null;}
 public static bool HoldForward(float now,float minimumUntil,float maximumUntil,bool airborne)=>now<minimumUntil||airborne&&now<maximumUntil;
 public static RouteLadderMarker.Line[] Marker(float x,float y,float z,float yaw){float dx=MathF.Cos(yaw*MathF.PI/180)*12,dy=MathF.Sin(yaw*MathF.PI/180)*12;return new[]{new RouteLadderMarker.Line(x-dx,y-dy,z+8,x,y,z+28),new RouteLadderMarker.Line(x,y,z+28,x+dx,y+dy,z+8),new RouteLadderMarker.Line(x,y,z+8,x,y,z+28)};}
}
