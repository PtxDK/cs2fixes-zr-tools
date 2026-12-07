namespace Nvm.Routes;
public readonly record struct RouteMarkerEdge(int From,int To);
public static class RouteMarkerSelection {
 public static HashSet<RouteMarkerEdge> Edges(IEnumerable<int> selected,int[][] outgoing){
  var points=selected.ToArray();var result=new HashSet<RouteMarkerEdge>();
  for(int i=1;i<points.Length;i++)if(outgoing[points[i-1]].Contains(points[i]))result.Add(new(points[i-1],points[i]));
  foreach(int point in points)if(outgoing[point].Length==0)result.Add(new(point,-1));return result;
 }
 public static bool Visible(bool optedIn,bool selected,bool activeOverlay)=>optedIn&&selected==activeOverlay;
}