using Nvm.Routes;
namespace BotNav;
public sealed class PositionJumpWatch {
 private bool initialized;private float x,y,z,time;
 public bool Observe(float now,float px,float py,float pz){
  float dt=now-time,dx=px-x,dy=py-y,dz=pz-z;bool jumped=initialized&&dt>0&&dt<=2&&dx*dx+dy*dy+dz*dz>MathF.Pow(MathF.Max(256,650*dt),2);
  initialized=true;x=px;y=py;z=pz;time=now;return jumped;
 }
}
public static class TraversalRecovery {
 public static bool DropHeight(float height)=>height>=32&&height<=256;
 public static int NearbyAfterJump(RouteGraph graph,float x,float y,float z){
  int result=-1;float best=float.MaxValue;
  for(int i=0;i<graph.Points.Length;i++){var p=graph.Points[i];if(p.Movement is not ("walk" or "crouch" or "jump")||MathF.Abs(p.Z-z)>32)continue;float dx=p.X-x,dy=p.Y-y,dz=p.Z-z,dist=dx*dx+dy*dy;if(dist>256*256)continue;float score=dist+4*dz*dz;if(score<best){result=i;best=score;}}
  return result;
 }
 public static (float X,float Y)[] CrawlOffsets(float dx,float dy){float length=MathF.Sqrt(dx*dx+dy*dy);if(length<1)return Array.Empty<(float,float)>();return new[]{24f,-24,48,-48,72,-72}.Select(side=>(-dy/length*side,dx/length*side)).ToArray();}
 public static int PipeExit(RouteGraph graph,int landing,float fromX,float fromY,float ladderYaw){
  var p=graph.Points[landing];float away=(ladderYaw+180)*MathF.PI/180;return graph.Next[landing].FirstOrDefault(i=>{var n=graph.Points[i];float dx=n.X-p.X,dy=n.Y-p.Y;return n.Movement is "walk" or "crouch"&&MathF.Abs(n.Z-p.Z)<=18&&dx*dx+dy*dy<=128*128&&(n.X-fromX)*MathF.Cos(away)+(n.Y-fromY)*MathF.Sin(away)>16;},landing);
 }
}
