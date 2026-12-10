using Nvm.ZRTools;
namespace Nvm.Routes;
// Jump points are takeoff positions. Their outgoing graph edge supplies the travel direction.
public static class RouteJump {
 public const float RunUpSeconds=.3f;
 public static string Toggle(string movement)=>movement switch {"walk"=>"jump","jump"=>"walk",_=>throw new InvalidOperationException("Ladder points cannot be changed into jump points.")};
 public static bool UseCrouch(bool overhead,int cycle)=>overhead||(cycle&1)!=0;
 public static bool CanReach(float dx,float dy,float dz,bool grounded)=>grounded&&dx*dx+dy*dy<=28*28&&MathF.Abs(dz)<=24;
 public static (float X,float Y)? Direction(float dx,float dy){float length=MathF.Sqrt(dx*dx+dy*dy);return float.IsFinite(length)&&length>=8?(dx/length,dy/length):null;}
 public static bool HoldForward(float now,float minimumUntil,float maximumUntil,bool airborne)=>now<minimumUntil||airborne&&now<maximumUntil;
 public static RouteLadderMarker.Line[] Marker(float x,float y,float z,float yaw){float dx=MathF.Cos(yaw*MathF.PI/180)*12,dy=MathF.Sin(yaw*MathF.PI/180)*12;return new[]{new RouteLadderMarker.Line(x-dx,y-dy,z+8,x,y,z+28),new RouteLadderMarker.Line(x,y,z+28,x+dx,y+dy,z+8),new RouteLadderMarker.Line(x,y,z+8,x,y,z+28)};}
}
