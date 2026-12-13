using Nvm.ZRTools;
namespace Nvm.Routes;
public static class RouteCrouch {
 public static bool Required(RouteGraph graph,GraphCursor cursor)=>graph.Points[cursor.TargetIndex].Movement=="crouch"||cursor.LastReached>=0&&graph.Points[cursor.LastReached].Movement=="crouch";
 public static bool DroppedBelow(float previousZ,float currentZ)=>previousZ-currentZ>18;
 public static bool LocalDrop(float dz)=>dz< -18&&dz>=-96;
 // A low roof over a crouched stick figure.
 public static RouteLadderMarker.Line[] Marker(float x,float y,float z)=>new[]{
  new RouteLadderMarker.Line(x-14,y,z+38,x+14,y,z+38),new(x-8,y,z+28,x,y,z+32),new(x,y,z+32,x+6,y,z+22),new(x+6,y,z+22,x-6,y,z+14),new(x-6,y,z+14,x+10,y,z+8),new(x+6,y,z+22,x+14,y,z+20)};
}
