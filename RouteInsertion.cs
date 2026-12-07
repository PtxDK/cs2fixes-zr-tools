namespace Nvm.Routes;
public sealed record RouteInsertionPlan(int[][] Routes,int Previous,int Next,bool OldEdgeRemains,bool NewEdgeExisted);
public readonly record struct RouteInsertionCandidate(int Route,int After,int Next);
public static class RouteInsertion {
 public static RouteInsertionCandidate[] Candidates(int[][] routes,int aimed,int preferred=-1){
  var matches=routes.SelectMany((route,index)=>Enumerable.Range(0,Math.Max(0,route.Length-1)).Where(i=>route[i]==aimed).Select(i=>new RouteInsertionCandidate(index,i,route[i+1]))).ToArray();
  var selected=matches.Where(c=>c.Route==preferred).ToArray();return selected.Length>0?selected:matches;
 }
 public static RouteInsertionPlan Plan(int[][] routes,int selected,int after,int point){
  if(selected<0||selected>=routes.Length||after<0||after>=routes[selected].Length-1||point<0)throw new ArgumentException("Choose a point with a successor on the selected route.");
  int previous=routes[selected][after],next=routes[selected][after+1];if(point==previous||point==next)throw new ArgumentException("The inserted point must differ from its neighbors.");
  bool HasEdge(int[][] paths,int from,int to)=>paths.Any(path=>path.Zip(path.Skip(1)).Any(pair=>pair.First==from&&pair.Second==to));
  bool existed=HasEdge(routes,previous,point);var updated=routes.Select(route=>route.ToArray()).ToArray();var changed=updated[selected].ToList();changed.Insert(after+1,point);updated[selected]=changed.ToArray();
  return new(updated,previous,next,HasEdge(updated,previous,next),existed);
 }
 public static (int From,int To,double Percent)[] Weights(IEnumerable<(int From,int To,double Percent)> original,RouteInsertionPlan plan,int inserted,bool continuationExisted){
  var result=original.ToList();
  if(plan.OldEdgeRemains){if(!plan.NewEdgeExisted)result.RemoveAll(w=>w.From==plan.Previous);}
  else{
   var transferred=result.Where(w=>w.From==plan.Previous).Select(w=>(From:w.From,To:w.To==plan.Next?inserted:w.To,Percent:w.Percent)).GroupBy(w=>w.To).Select(g=>(From:plan.Previous,To:g.Key,Percent:g.Sum(w=>w.Percent))).ToArray();
   result.RemoveAll(w=>w.From==plan.Previous);result.AddRange(transferred);
  }
  if(!continuationExisted)result.RemoveAll(w=>w.From==inserted);return result.ToArray();
 }

}