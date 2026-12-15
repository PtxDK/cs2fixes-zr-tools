using Nvm.Routes;
namespace BotNav;
public sealed class PositionJumpWatch {
 private bool initialized;private float x,y,z,time;
 public bool Observe(float now,float px,float py,float pz){
  float dt=now-time,dx=px-x,dy=py-y,dz=pz-z;bool jumped=initialized&&dt>0&&dt<=2&&dx*dx+dy*dy+dz*dz>MathF.Pow(MathF.Max(256,650*dt),2);
  initialized=true;x=px;y=py;z=pz;time=now;return jumped;
 }
}
public sealed class FailedApproachWatch {
 private float since=-1,x,y,z;
 public bool Observe(float now,bool eligible,float px,float py,float pz){
  if(!eligible){since=-1;return false;}
  if(since<0||now<since||(px-x)*(px-x)+(py-y)*(py-y)+(pz-z)*(pz-z)>24*24){since=now;x=px;y=py;z=pz;return false;}
  if(now-since<6)return false;since=now;return true;
 }
}
public static class TraversalRecovery {
 public static int[] RetryApproaches(RouteGraph graph,GraphCursor cursor,float x,float y,float z){
  var queue=new Queue<(int Node,int Depth)>();var seen=new HashSet<int>();var candidates=new List<(int Point,float Score)>();queue.Enqueue((cursor.TargetIndex,0));
  while(queue.Count>0){var item=queue.Dequeue();if(!seen.Add(item.Node))continue;var p=graph.Points[item.Node];float dx=p.X-x,dy=p.Y-y,dz=p.Z-z,dist=dx*dx+dy*dy;
   if(item.Depth>0&&cursor.CanRejoin(item.Node)&&p.Movement is "walk" or "slow" or "jump" or "crouch"&&MathF.Abs(dz)<=24&&dist>=32*32&&dist<=256*256)candidates.Add((item.Node,dist+4*dz*dz+(p.Movement=="crouch"?64*64:0)));
   if(item.Depth<GraphCursor.BackwardPointLimit)foreach(int prior in graph.Previous[item.Node])queue.Enqueue((prior,item.Depth+1));
  }
  return candidates.OrderBy(c=>c.Score).Select(c=>c.Point).Take(8).ToArray();
 }
 public static bool DropHeight(float height)=>height>=32&&height<=256;
 public static int NearbyAfterJump(RouteGraph graph,float x,float y,float z){
  int result=-1;float best=float.MaxValue;
  for(int i=0;i<graph.Points.Length;i++){var p=graph.Points[i];if(p.Movement is not ("walk" or "slow" or "wait" or "stack" or "crouch" or "jump")||MathF.Abs(p.Z-z)>32)continue;float dx=p.X-x,dy=p.Y-y,dz=p.Z-z,dist=dx*dx+dy*dy;if(dist>256*256)continue;float score=dist+4*dz*dz;if(score<best){result=i;best=score;}}
  return result;
 }
 public static (float X,float Y)[] CrawlOffsets(float dx,float dy){float length=MathF.Sqrt(dx*dx+dy*dy);if(length<1)return Array.Empty<(float,float)>();return new[]{24f,-24,48,-48,72,-72}.Select(side=>(-dy/length*side,dx/length*side)).ToArray();}
 public static int PipeExit(RouteGraph graph,int landing,float fromX,float fromY,float ladderYaw){
  var p=graph.Points[landing];float away=(ladderYaw+180)*MathF.PI/180;return graph.Next[landing].FirstOrDefault(i=>{var n=graph.Points[i];float dx=n.X-p.X,dy=n.Y-p.Y;return n.Movement is "walk" or "slow" or "crouch"&&MathF.Abs(n.Z-p.Z)<=18&&dx*dx+dy*dy<=128*128&&(n.X-fromX)*MathF.Cos(away)+(n.Y-fromY)*MathF.Sin(away)>16;},landing);
 }
}

public static class MoriaBridge {
 // Local steering hint for the lower bridge, independent of editor numbering.
 public static (float X,float Y,float Z)? Bend(float x,float y,float z,float tx,float ty,float tz){
  if(x is >1840 and <2080&&y is < -800 and > -1010&&z is > -85 and <0&&
     tx is >1900 and <2020&&ty is < -1020 and > -1150&&tz is > -90 and < -30)
   return (1918,Math.Max(-1050,y-70),-64);
  return null;
 }
}
