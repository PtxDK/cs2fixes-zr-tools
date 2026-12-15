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
 // Once guidance owns an approach, a missed mount must not keep pushing away from the face.
 public static Input Remount(float dx,float dy,float faceYaw){
  var input=Calculate(dx,dy,faceYaw);
  if(input.ForwardGap>=-8)return input;
  float distance=MathF.Sqrt(dx*dx+dy*dy);
  return new(dx/distance,dy/distance,true,input.ForwardGap);
 }
 public static Input Calculate(float dx,float dy,float faceYaw){
  float angle=faceYaw*MathF.PI/180,fx=MathF.Cos(angle),fy=MathF.Sin(angle),sx=-fy,sy=fx;
  float lateral=dx*sx+dy*sy,forward=dx*fx+dy*fy;
  if(MathF.Abs(lateral)<=8)return new(fx,fy,false,forward);
  float side=MathF.Sign(lateral),push=forward>24?.25f:0,length=MathF.Sqrt(1+push*push);
  return new((sx*side+fx*push)/length,(sy*side+fy*push)/length,true,forward);
 }
}
