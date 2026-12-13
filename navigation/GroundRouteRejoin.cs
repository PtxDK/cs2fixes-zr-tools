using Nvm.Routes;
namespace BotNav;
public static class GroundRouteRejoin {
 public static int Select(RouteGraph graph,float x,float y,float z,Func<int,bool>? allowed=null){
  int result=-1;double best=double.MaxValue;
  for(int i=0;i<graph.Points.Length;i++){
   var p=graph.Points[i];if(allowed!=null&&!allowed(i))continue;if(p.Movement!="walk"||graph.Next[i].Length==0||Math.Abs(p.Z-z)>64)continue;
   double horizontal=Math.Pow(p.X-x,2)+Math.Pow(p.Y-y,2);if(horizontal>768*768)continue;
   double distance=horizontal+4*Math.Pow(p.Z-z,2);if(distance<best){best=distance;result=i;}
  }
  return result;
 }
}
