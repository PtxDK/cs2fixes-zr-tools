#nullable enable
namespace Nvm.Routes;
public sealed record RouteDeletionPlan(int[][] Routes,int[][] Connections,int[] KeptPoints,int[] ChangedSources);
public static class RouteDeletion {
 public static RouteDeletionPlan Plan(RouteGraph graph,int[][] routes,int node){
  if(node<0||node>=graph.Points.Length)throw new ArgumentOutOfRangeException(nameof(node));
  var kept=Enumerable.Range(0,graph.Points.Length).Where(i=>i!=node).ToArray();
  var remap=kept.Select((old,index)=>(old,index)).ToDictionary(p=>p.old,p=>p.index);
  int[] Clean(int[] route){var result=new List<int>();foreach(int i in route.Where(i=>i!=node)){if(result.Count==0||result[^1]!=remap[i])result.Add(remap[i]);}return result.ToArray();}
  var paths=routes.Select(Clean).ToArray();
  var edges=kept.ToDictionary(i=>i,i=>graph.Next[i].Where(to=>to!=node).ToHashSet());
  foreach(int from in kept.Where(i=>graph.Next[i].Contains(node)))foreach(int to in graph.Next[node])if(to!=from&&to!=node)edges[from].Add(to);
  var existing=new HashSet<(int From,int To)>();foreach(var path in paths)for(int i=1;i<path.Length;i++)existing.Add((path[i-1],path[i]));
  var connections=new List<int[]>();foreach(int from in kept)foreach(int to in edges[from].OrderBy(i=>i))if(existing.Add((remap[from],remap[to])))connections.Add(new[]{remap[from],remap[to]});
  var changed=kept.Where(i=>!graph.Next[i].ToHashSet().SetEquals(edges[i])).ToArray();
  // Validate the contracted topology before the editor touches its file.
  _=new RouteGraph(kept.Select(i=>graph.Points[i]).ToArray(),paths.Concat(connections));
  return new(paths,connections.ToArray(),kept,changed);
 }
}