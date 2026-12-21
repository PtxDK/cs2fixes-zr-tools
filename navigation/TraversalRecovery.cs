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
  for(int i=0;i<graph.Points.Length;i++){var p=graph.Points[i];if(p.Movement is not ("walk" or "try" or "lock" or "slow" or "wait" or "stack" or "crouch" or "jump")||MathF.Abs(p.Z-z)>32)continue;float dx=p.X-x,dy=p.Y-y,dz=p.Z-z,dist=dx*dx+dy*dy;if(dist>256*256)continue;float score=dist+4*dz*dz;if(score<best){result=i;best=score;}}
  return result;
 }
 public static (float X,float Y)[] LocalCrawlSteps(float dx,float dy,int attempt){
  float length=MathF.Sqrt(dx*dx+dy*dy);
  if(length<24)return Array.Empty<(float,float)>();
  float fx=dx/length,fy=dy/length,side=(attempt&1)==0?1:-1;
  return new[]{(16f,28f),(0f,28f),(-12f,24f)}.SelectMany(pair=>new[]{side,-side}.Select(sign=>
   (fx*pair.Item1-fy*sign*pair.Item2,fy*pair.Item1+fx*sign*pair.Item2))).ToArray();
 }
 public static (float X,float Y)[] CrawlOffsets(float dx,float dy){float length=MathF.Sqrt(dx*dx+dy*dy);if(length<1)return Array.Empty<(float,float)>();return new[]{24f,-24,48,-48,72,-72}.Select(side=>(-dy/length*side,dx/length*side)).ToArray();}
 public static int PipeExit(RouteGraph graph,int landing,float fromX,float fromY,float ladderYaw){
  var p=graph.Points[landing];float away=(ladderYaw+180)*MathF.PI/180;return graph.Next[landing].FirstOrDefault(i=>{var n=graph.Points[i];float dx=n.X-p.X,dy=n.Y-p.Y;return n.Movement is "walk" or "slow" or "crouch"&&MathF.Abs(n.Z-p.Z)<=18&&dx*dx+dy*dy<=128*128&&(n.X-fromX)*MathF.Cos(away)+(n.Y-fromY)*MathF.Sin(away)>16;},landing);
 }
}

// Local coordinates only. These predicates are also exercised after rotating
// and translating the same layouts in the state tests.
public static class RouteTerrain {
 public static bool Inclined(GraphPoint a,GraphPoint b){
  if(a.Movement!="ladder"||b.Movement!="ladder"||b.Z-a.Z<30)return false;
  float dx=b.X-a.X,dy=b.Y-a.Y,dz=b.Z-a.Z,span=dx*dx+dy*dy;
  if(span<4*4||span>128*128||span>dz*dz)return false;
  float heading=(a.LadderYaw??b.LadderYaw??0)*MathF.PI/180;
  return dx*MathF.Cos(heading)+dy*MathF.Sin(heading)>MathF.Sqrt(span)*.55f;
 }
 public static bool[] InclinedClimbs(RouteGraph graph){
  var result=new bool[graph.Points.Length];
  for(int i=0;i<result.Length;i++)foreach(int n in graph.Next[i])
   if(Inclined(graph.Points[i],graph.Points[n]))result[i]=result[n]=true;
  for(int i=0;i<result.Length;i++)if(graph.Points[i].Movement=="walk"&&
   (graph.Next[i].Any(n=>graph.Points[n].Movement=="ladder"&&result[n])||
    graph.Previous[i].Any(n=>graph.Points[n].Movement=="ladder"&&result[n])))result[i]=true;
  return result;
 }
 public static (float X,float Y) Ahead(float x,float y,float tx,float ty,float limit,float side=0){
  float dx=tx-x,dy=ty-y,d=MathF.Sqrt(dx*dx+dy*dy);
  if(d<1)return (x,y);
  float step=Math.Min(limit,d);
  return (x+(dx*step-dy*side)/d,y+(dy*step+dx*side)/d);
 }
 public static float SafeFraction(int missing,int samples)=>Math.Clamp((missing-3f)/samples,0,1);
 public static bool LowObstacle(bool low,bool high,bool landing)=>low&&!high&&landing;
 public static bool Narrow(bool center,bool left,bool right)=>center&&(!left||!right);
}
