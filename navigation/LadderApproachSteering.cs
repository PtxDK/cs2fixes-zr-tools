using Nvm.Routes;
namespace BotNav;
public static class LadderApproachSteering {
 public static float? BaseHeight(RouteGraph graph,int target){
  var queue=new Queue<int>();var seen=new HashSet<int>{target};queue.Enqueue(target);float? best=null;
  for(int depth=0;queue.Count>0&&depth<32;depth++){
   int count=queue.Count;
   while(count-->0){int current=queue.Dequeue();for(int i=0;i<graph.Points.Length;i++){
    if(!graph.Next[i].Contains(current)||!seen.Add(i))continue;
    var p=graph.Points[i];if(p.Movement=="ladder")queue.Enqueue(i);else if(p.Z<graph.Points[target].Z-16&&(!best.HasValue||p.Z>best))best=p.Z;
   }}
   if(best.HasValue)return best;
  }
  return null;
 }
 public readonly record struct Input(float X,float Y,bool Aligning,float ForwardGap);
 // On the small landing between climbs, return to the marker before pushing forward.
 public static Input Transfer(float dx,float dy,float faceYaw){
  var input=Calculate(dx,dy,faceYaw);
  float distance=MathF.Sqrt(dx*dx+dy*dy);
  if(input.ForwardGap>=-8||distance>80)return input;
  return new(dx/distance,dy/distance,true,input.ForwardGap);
 }
 public static bool LevelTransfer(RouteGraph graph,int index,float z,float distance){
  var target=graph.Points[index];
  return target.Movement=="walk"&&MathF.Abs(target.Z-z)<=32&&distance<=144&&graph.Next[index].Length==1&&graph.Points[graph.Next[index][0]].Movement=="ladder"&&!graph.DescendingLadders[graph.Next[index][0]];
 }
 public static float Center(float dx,float dy,float yaw){
  float a=yaw*MathF.PI/180;
  float offset=dy*MathF.Cos(a)-dx*MathF.Sin(a);
  return MathF.Abs(offset)<=10?0:Math.Clamp(offset/60,-.65f,.65f);
 }
 public static Input Calculate(float dx,float dy,float faceYaw){
  float angle=faceYaw*MathF.PI/180,fx=MathF.Cos(angle),fy=MathF.Sin(angle),sx=-fy,sy=fx;
  float lateral=dx*sx+dy*sy,forward=dx*fx+dy*fy;
  if(MathF.Abs(lateral)<=8)return new(fx,fy,false,forward);
  float side=MathF.Sign(lateral),push=forward>24?.25f:0,length=MathF.Sqrt(1+push*push);
  return new((sx*side+fx*push)/length,(sy*side+fy*push)/length,true,forward);
 }
}
