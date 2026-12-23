#nullable enable
using System.Text.Json;
namespace Nvm.Routes;
public sealed record AttackTarget(float X,float Y,float Z,string EntityClass="",string EntityName="");
public readonly record struct GraphPoint(float X,float Y,float Z,string Movement="walk",float? LadderYaw=null,AttackTarget? Attack=null);
public sealed class RouteGraph {
 public GraphPoint[] Points {get;}
 public int FinishIndex {get;private init;}=-1;
 public int[][] Next {get;}
 public int[][] Previous {get;}
 public double[][] Percent {get;}
 public int[][] AttackGroups {get;}
 public bool[] TightCorners {get;}
 public bool[] DescendingLadders {get;}
 public RouteGraph(GraphPoint[] points,IEnumerable<int[]> routes,IEnumerable<(int From,int To,double Percent)>? weights=null){
  if(points.Length>4096||points.Any(p=>!float.IsFinite(p.X)||!float.IsFinite(p.Y)||!float.IsFinite(p.Z)))throw new InvalidOperationException("Invalid route points.");
  if(points.Any(p=>p.Movement is not ("walk" or "try" or "lock" or "slow" or "wait" or "stack" or "ride" or "ladder" or "jump" or "attack" or "crouch")||(p.Movement=="ladder"&&(!p.LadderYaw.HasValue||!float.IsFinite(p.LadderYaw.Value)))))throw new InvalidOperationException("Invalid route movement instruction.");
  if(points.Any(p=>p.Movement=="attack"&&(p.Attack is not {} a||!float.IsFinite(a.X)||!float.IsFinite(a.Y)||!float.IsFinite(a.Z)||Math.Abs(a.X)>1000000||Math.Abs(a.Y)>1000000||Math.Abs(a.Z)>1000000||a.EntityClass.Length>256||a.EntityName.Length>256)))throw new InvalidOperationException("Invalid attack target.");
  Points=points;var edges=points.Select(_=>new HashSet<int>()).ToArray();
  foreach(var route in routes){if(route.Length>4096||route.Any(i=>i<0||i>=points.Length))throw new InvalidOperationException("Invalid route node reference.");for(int i=1;i<route.Length;i++){if(route[i]==route[i-1])throw new InvalidOperationException("A route cannot link a point to itself.");edges[route[i-1]].Add(route[i]);}}
    Next=edges.Select(e=>e.OrderBy(i=>i).ToArray()).ToArray();
  var incoming=points.Select(_=>new List<int>()).ToArray();for(int from=0;from<Next.Length;from++)foreach(int to in Next[from])incoming[to].Add(from);
  Previous=incoming.Select(p=>p.ToArray()).ToArray();
  DescendingLadders=Enumerable.Range(0,points.Length).Select(i=>points[i].Movement=="ladder"&&incoming[i].Any(prior=>points[prior].Z>points[i].Z+16)&&!incoming[i].Any(prior=>points[prior].Z<points[i].Z-16)).ToArray();
  TightCorners=new bool[points.Length];
  for(int i=0;i<points.Length;i++)foreach(int prev in incoming[i])foreach(int next in Next[i]){
   float ax=points[i].X-points[prev].X,ay=points[i].Y-points[prev].Y,bx=points[next].X-points[i].X,by=points[next].Y-points[i].Y;
   float a=MathF.Sqrt(ax*ax+ay*ay),b=MathF.Sqrt(bx*bx+by*by);
   if(a>=32&&b>=32&&(ax*bx+ay*by)/(a*b)<.7072f)TightCorners[i]=true;
  }
  if(Next.Any(e=>e.Length>100))throw new InvalidOperationException("A junction supports at most 100 exits.");
  AttackGroups=points.Select(_=>Array.Empty<int>()).ToArray();var parent=Enumerable.Range(0,points.Length).ToArray();
  int Root(int n){while(parent[n]!=n){parent[n]=parent[parent[n]];n=parent[n];}return n;}
  for(int from=0;from<points.Length;from++)if(points[from].Movement=="attack")foreach(int to in Next[from])if(points[to].Movement=="attack")parent[Root(to)]=Root(from);
  foreach(var group in Enumerable.Range(0,points.Length).Where(i=>points[i].Movement=="attack").GroupBy(Root)){var members=group.OrderBy(i=>i).ToArray();foreach(int i in members)AttackGroups[i]=members;}
  Percent=Next.Select(e=>e.Select(_=>100.0/e.Length).ToArray()).ToArray();
  if(weights!=null)foreach(var group in weights.GroupBy(w=>w.From)){
   if(group.Key<0||group.Key>=points.Length)throw new InvalidOperationException("Invalid weighted junction.");
   var values=group.ToArray();var exits=Next[group.Key];
   if(values.Length!=exits.Length||values.Select(v=>v.To).Distinct().Count()!=values.Length||values.Any(v=>!exits.Contains(v.To)||!double.IsFinite(v.Percent)||v.Percent<1)||Math.Abs(values.Sum(v=>v.Percent)-100)>.001)throw new InvalidOperationException("Junction percentages must cover every exit and total 100.");
   Percent[group.Key]=exits.Select(to=>values.Single(v=>v.To==to).Percent).ToArray();
  }
 }
 public static RouteGraph Parse(string json,string map){
  using var doc=JsonDocument.Parse(json);var root=doc.RootElement;
  int version=root.GetProperty("version").GetInt32();if(version is not (1 or 2)||root.GetProperty("map").GetString()!=map)throw new InvalidOperationException("Unsupported route version or map mismatch.");
  var points=root.GetProperty("points").EnumerateArray().Select(p=>new GraphPoint(p.GetProperty("x").GetSingle(),p.GetProperty("y").GetSingle(),p.GetProperty("z").GetSingle(),p.TryGetProperty("movement",out var movement)?movement.GetString()??"walk":"walk",p.TryGetProperty("ladderYaw",out var yaw)&&yaw.ValueKind!=JsonValueKind.Null?yaw.GetSingle():null,p.TryGetProperty("attack",out var attack)&&attack.ValueKind==JsonValueKind.Object?new AttackTarget(attack.GetProperty("x").GetSingle(),attack.GetProperty("y").GetSingle(),attack.GetProperty("z").GetSingle(),attack.TryGetProperty("entityClass",out var cls)?cls.GetString()??"":"",attack.TryGetProperty("entityName",out var nm)?nm.GetString()??"":""):null)).ToArray();
  var routes=version==1?new[]{Enumerable.Range(0,points.Length).ToArray()}:root.GetProperty("routes").EnumerateArray().Select(p=>p.GetProperty("points").EnumerateArray().Select(i=>i.GetInt32()).ToArray()).ToArray();
  if(routes.Length>1024)throw new InvalidOperationException("Too many routes.");
  if(version==2){var ids=root.GetProperty("routes").EnumerateArray().Select(p=>p.GetProperty("id").GetString()).ToArray();if(ids.Any(string.IsNullOrWhiteSpace)||ids.Distinct().Count()!=ids.Length)throw new InvalidOperationException("Route IDs must be unique.");if(routes.SelectMany(p=>p).Distinct().Count()!=points.Length)throw new InvalidOperationException("Unreferenced route point.");}
    var weights=root.TryGetProperty("weights",out var w)?w.EnumerateArray().Select(e=>(e.GetProperty("from").GetInt32(),e.GetProperty("to").GetInt32(),e.GetProperty("percent").GetDouble())).ToArray():null;
  int finish=Array.FindIndex(root.GetProperty("points").EnumerateArray().ToArray(),p=>p.TryGetProperty("win",out var win)&&win.ValueKind==JsonValueKind.True);
  return new(points,routes,weights){FinishIndex=finish};
 }
 public int Nearest(float x,float y,float z){int nearest=-1;double best=double.MaxValue;for(int i=0;i<Points.Length;i++){var p=Points[i];double d=Math.Pow(p.X-x,2)+Math.Pow(p.Y-y,2)+4*Math.Pow(p.Z-z,2);if(d<best){nearest=i;best=d;}}return nearest;}
}
public readonly record struct GraphArrival(int Point,bool Backward,bool Completed);
public sealed class GraphCursor {
 private readonly RouteGraph graph;private readonly Func<double> random;
 private readonly HashSet<int> contacts=new(),attempted=new(),passedAttackApproach=new();private readonly List<int> history=new();
 public const int BackwardPointLimit=8;
 private readonly HashSet<int> forwardWindow=new(),backwardWindow=new();private int progressTarget,lastReached=-1;
 public int LastReached=>lastReached;
 // A TRY is scoped to one bot and the stretch between a split and the next
 // merge, split or deliberate interaction. Only retrace actually visited nodes.
 private const int TrialWaypointLimit=20;
 private sealed class Trial(int fork){
  public readonly int Fork=fork;
  public readonly List<int> Trail=new(){fork};
  public readonly HashSet<int> Failed=new();
  public int Exit,Reverse=-1,Sampled=-1;
  public float Since,Best;
 }
 private Trial? trial;
 public bool Returning=>trial is {Reverse:>=0};
 public int TrialFork=>trial?.Fork??-1;
 public bool CheckTrial(float now,float x,float y,float z,bool paused){
  var t=trial;
  if(t==null||Finished)return false;
  if(paused){t.Sampled=-1;return false;}
  var goal=graph.Points[TargetIndex];
  float distance=MathF.Sqrt((goal.X-x)*(goal.X-x)+(goal.Y-y)*(goal.Y-y)+(goal.Z-z)*(goal.Z-z));
  if(t.Sampled!=TargetIndex||distance<=t.Best-20){
   t.Sampled=TargetIndex;t.Best=distance;t.Since=now;return false;
  }
  if(now-t.Since<6)return false;
  if(Returning){trial=null;return false;} // A blocked way back falls through to ordinary recovery.
  t.Failed.Add(t.Exit);t.Reverse=t.Trail.Count-1;t.Sampled=-1;
  RecoveryAnchor=-1;Stage=progressTarget=t.Trail[t.Reverse];RefreshRecoveryWindow();
  return true;
 }
 private int TrialExit(Trial t){
  var exits=graph.Next[t.Fork];var weights=graph.Percent[t.Fork];
  if(t.Failed.Count==exits.Length)t.Failed.Clear();
  double total=0;
  for(int i=0;i<exits.Length;i++)if(!t.Failed.Contains(exits[i]))total+=weights[i];
  double roll=Math.Clamp(random(),0,1)*total;int chosen=-1;
  for(int i=0;i<exits.Length;i++){
   if(t.Failed.Contains(exits[i]))continue;
   chosen=exits[i];roll-=weights[i];if(roll<0)break;
  }
  t.Exit=chosen;t.Sampled=-1;return chosen;
 }
 public bool RouteLocked=>!Finished&&(Returning||graph.Points[TargetIndex].Movement=="lock"||
  lastReached>=0&&graph.Points[lastReached].Movement=="lock");
 public int ProgressTarget=>progressTarget;
 public IReadOnlyCollection<int> BackwardWindow=>backwardWindow;
 private void RefreshRecoveryWindow(){
  forwardWindow.Clear();backwardWindow.Clear();var queue=new Queue<(int Node,int Depth)>();queue.Enqueue((progressTarget,0));
  while(queue.Count>0){var item=queue.Dequeue();if(!forwardWindow.Add(item.Node))continue;foreach(int next in graph.Next[item.Node])queue.Enqueue((next,item.Depth+1));}
  queue.Enqueue((progressTarget,0));while(queue.Count>0){var item=queue.Dequeue();if(!backwardWindow.Add(item.Node)||item.Depth>=BackwardPointLimit)continue;foreach(int prior in graph.Previous[item.Node])queue.Enqueue((prior,item.Depth+1));}
 }
 public bool CanRejoin(int point){
  if(point<0||point>=graph.Points.Length)return false;
  if(point==TargetIndex||point==Stage)return true;
  if(trial!=null)return false;
  int visited=history.LastIndexOf(point);
  if(visited>=0)return visited>=Math.Max(0,history.Count-BackwardPointLimit)&&backwardWindow.Contains(point);
  return forwardWindow.Contains(point)||backwardWindow.Contains(point);
 }
 public bool RecoverAt(int point){if(!CanRejoin(point))return false;RecoveryAnchor=point;Finished=false;return true;}

 public int Stage {get;private set;}
 public int TargetIndex=>RecoveryAnchor>=0?RecoveryAnchor:Stage;
 public int RecoveryAnchor {get;private set;}=-1;
 public bool Finished {get;private set;}
 public GraphCursor(RouteGraph graph,int start,Func<double>? random=null){if(start<0||start>=graph.Points.Length)throw new ArgumentException("Invalid route start.");this.graph=graph;Stage=start;progressTarget=start;this.random=random??(()=>Random.Shared.NextDouble());RefreshRecoveryWindow();}
 public bool IsVerticalBoarding(int point)=>graph.Points[point].Movement=="walk"&&graph.Next[point].Any(next=>graph.Points[next].Movement=="walk"&&Math.Abs(graph.Points[next].Z-graph.Points[point].Z)>96&&Math.Pow(graph.Points[next].X-graph.Points[point].X,2)+Math.Pow(graph.Points[next].Y-graph.Points[point].Y,2)<=64*64);
 private bool Near(int i,float x,float y,float z,float radius,float height){var p=graph.Points[i];if(IsVerticalBoarding(i)){radius=Math.Min(radius,24);height=Math.Min(height,24);}if(graph.TightCorners[i]){radius=Math.Min(radius,24);height=Math.Min(height,24);}if(i==TargetIndex&&lastReached>=0&&graph.Points[lastReached].Movement=="crouch"){radius=Math.Min(radius,24);height=Math.Min(height,24);}if(Returning||p.Movement is "try" or "crouch" or "wait" or "stack" or "ride"){radius=Math.Min(radius,24);height=Math.Min(height,24);}else if(p.Movement=="jump"){radius=Math.Min(radius,28);height=Math.Min(height,24);}else if(p.Movement=="ladder"){radius=Math.Min(radius,32);height=Math.Min(height,16);}else if(graph.Next[i].Any(next=>graph.Points[next].Movement=="ladder")){radius=Math.Min(radius,24);height=Math.Min(height,32);}return Math.Pow(p.X-x,2)+Math.Pow(p.Y-y,2)<=radius*radius&&Math.Abs(p.Z-z)<=height;}
 public GraphArrival? Observe(float x,float y,float z,float radius,float height,float rejoin,bool climbing=false,Func<int,bool>? accessible=null){
  if(!Finished&&graph.Points[TargetIndex].Movement is "attack" or "wait" or "stack" or "ride")return null;
  var entered=new List<int>();for(int i=0;i<graph.Points.Length;i++){if(contacts.Contains(i)){if(!Near(i,x,y,z,rejoin*1.5f,height*1.5f))contacts.Remove(i);}else if(Near(i,x,y,z,rejoin,height)){contacts.Add(i);entered.Add(i);}}
  bool blockedTarget=Near(TargetIndex,x,y,z,radius,height)&&!(accessible?.Invoke(TargetIndex)??true);
  int reached=Near(TargetIndex,x,y,z,radius,height)&&!Finished&&!blockedTarget?TargetIndex:-1;
  // A 250 ms sample can skip a narrow height band; accept passed climb markers on this ladder's corridor.
  if(!Finished&&(climbing||graph.DescendingLadders[TargetIndex])&&graph.Points[TargetIndex].Movement=="ladder"){
   var target=graph.Points[TargetIndex];if(Math.Pow(target.X-x,2)+Math.Pow(target.Y-y,2)<=64*64&&(graph.DescendingLadders[TargetIndex]?z<=target.Z+16:z>=target.Z-16))reached=TargetIndex;
  }
  var corner=graph.Points[TargetIndex];bool approachingCorner=graph.TightCorners[TargetIndex]&&Math.Pow(corner.X-x,2)+Math.Pow(corner.Y-y,2)<=256*256&&Math.Abs(corner.Z-z)<=64;
  if(reached<0&&trial==null&&graph.Points[TargetIndex].Movement!="try"&&!blockedTarget&&!approachingCorner&&!IsVerticalBoarding(TargetIndex)&&graph.Points[TargetIndex].Movement is not ("ladder" or "jump" or "crouch")){double best=double.MaxValue;foreach(int i in entered){if(!CanRejoin(i)||graph.Points[i].Movement is "attack" or "wait" or "stack" or "ride"||RecoveryAnchor<0&&passedAttackApproach.Contains(i))continue;if(!(accessible?.Invoke(i)??true))continue;var p=graph.Points[i];double d=Math.Pow(p.X-x,2)+Math.Pow(p.Y-y,2);if(d<best){reached=i;best=d;}}}
  if(reached<0)return null;
  return Arrive(reached);
 }
 public void SealAttackPassage(){foreach(int i in history)passedAttackApproach.Add(i);}
 public bool FollowConnectedClimb(float x,float y,float z){
  int i=TargetIndex;
  if(Finished||graph.Points[i].Movement!="walk"||graph.Next[i].Length!=1||z<graph.Points[i].Z+20)return false;
  int next=graph.Next[i][0];var n=graph.Points[next];
  if(n.Movement!="ladder"||graph.DescendingLadders[next]||Math.Pow(n.X-x,2)+Math.Pow(n.Y-y,2)>64*64)return false;
  Arrive(i);return true;
 }
 // Rejoin a nearby approach after falling below a marked takeoff. Follow only
 // the connected walk prefix. Never cross a junction or a mandatory action.
 // After falling off a stack of boxes, retry the lower launch. Only
 // retrace the same chain, never skip an action on the way forward.
 public int LowerBoxRunUp(float x,float y,float z,Func<int,bool> accessible){
  int current=TargetIndex;
  if(Finished||trial!=null||graph.Points[current].Movement!="jump"||graph.Points[current].Z-z<88)return -1;
  bool box=false;
  for(int step=0;step<BackwardPointLimit;step++){
   if(graph.Previous[current] is not [var prior]||graph.Next[prior].Length!=1||passedAttackApproach.Contains(prior))break;
   var p=graph.Points[prior];
   if(p.Movement=="crouch"){
    if(graph.Previous[prior] is not [var start]||graph.Points[start].Movement!="jump"||
       !RouteJump.RaisedCrouch(p.Z-graph.Points[start].Z))break;
    box=true;
   }else if(p.Movement is not ("walk" or "jump"))break;
   current=prior;
   if(!box||p.Movement=="crouch"||!CanRejoin(current)||Math.Abs(p.Z-z)>18)continue;
   if(Math.Pow(p.X-x,2)+Math.Pow(p.Y-y,2)<=512*512&&accessible(current))return current;
  }
  return -1;
 }
 public int LowerTakeoffApproach(float x,float y,float z,Func<int,bool> accessible){
  int current=TargetIndex;
  if(Finished||trial!=null||graph.Points[current].Movement!="jump"||graph.Points[current].Z-z<96)return -1;
  int best=-1;double distance=160*160;
  for(int step=0;step<BackwardPointLimit;step++){
   if(graph.Previous[current].Length!=1)break;
   current=graph.Previous[current][0];var p=graph.Points[current];
   if(p.Movement is not ("walk" or "jump")||graph.Next[current].Length!=1||passedAttackApproach.Contains(current))break;
   if(p.Movement=="jump")continue;
   if(!CanRejoin(current)||Math.Abs(p.Z-z)>32)continue;
   double d=Math.Pow(p.X-x,2)+Math.Pow(p.Y-y,2)+4*Math.Pow(p.Z-z,2);
   if(d<distance&&accessible(current)){distance=d;best=current;}
  }
  return best;
 }
 // A lost landing is not an arrival. Select a connected goal without
 // consuming it, rolling a junction or advancing through required actions.
 public bool RedirectMissingLanding(Func<int,bool> missing,Func<int,bool> reachable){
  if(Finished||trial!=null||RecoveryAnchor>=0&&RecoveryAnchor!=lastReached)return false;
  int i=Stage;
  if(graph.Points[i].Movement!="jump"&&(lastReached<0||graph.Points[lastReached].Movement!="jump"))return false;
  for(int step=0;step<4;step++){
   if(graph.Points[i].Movement is not ("walk" or "jump")||graph.Next[i].Length!=1||
      graph.Previous[i].Length>1||!missing(i))return false;
   i=graph.Next[i][0];
   if(i==Stage||i==lastReached||graph.Points[i].Movement is not ("walk" or "jump"))return false;
   if(!reachable(i))continue;
   RecoveryAnchor=-1;Stage=progressTarget=i;attempted.Clear();RefreshRecoveryWindow();
   return true;
  }
  return false;
 }
 public int LowerClimb(float x,float y,float z){
  if(Finished||graph.Points[TargetIndex].Z-z<96)return -1;
  int best=-1;double distance=double.MaxValue;
  foreach(int i in backwardWindow){
   var p=graph.Points[i];float dz=p.Z-z;
   if(!CanRejoin(i)||p.Movement!="ladder"||graph.DescendingLadders[i]||dz< -16||dz>180)continue;
   double xy=Math.Pow(p.X-x,2)+Math.Pow(p.Y-y,2);
   if(xy>64*64||xy+dz*dz>=distance)continue;
   best=i;distance=xy+dz*dz;
  }
  return best;
 }
 public GraphArrival CompleteWaitPoint(){if(Finished||graph.Points[TargetIndex].Movement is not ("wait" or "stack" or "ride"))throw new InvalidOperationException("No wait point is targeted.");return Arrive(TargetIndex);}
 public GraphArrival CompleteAttackPoint(){if(Finished||graph.Points[TargetIndex].Movement!="attack")throw new InvalidOperationException("No attack point is targeted.");return Arrive(TargetIndex);}
 private GraphArrival Arrive(int reached){
  if(trial is {Reverse:>=0} back){
   lastReached=reached;RecoveryAnchor=-1;attempted.Clear();
   Stage=--back.Reverse>=0?back.Trail[back.Reverse]:TrialExit(back);
   if(back.Reverse<0)back.Trail.RemoveRange(1,back.Trail.Count-1);
   progressTarget=Stage;RefreshRecoveryWindow();
   return new(reached,true,false);
  }
  bool rejoined=reached!=Stage||Finished;int visited=history.LastIndexOf(reached);
  bool advances=visited<0&&forwardWindow.Contains(reached)||visited>=0&&visited<Math.Max(0,history.Count-BackwardPointLimit)&&reached==Stage&&RecoveryAnchor<0;
  RecoveryAnchor=-1;attempted.Clear();lastReached=reached;
  if(advances){history.Add(reached);if(history.Count>128)history.RemoveAt(0);}
  var exits=graph.Next[reached];Finished=exits.Length==0;
  bool wasTrying=trial!=null;
  if(trial!=null){
   // Trail includes the fork, but not the waypoint just reached.
   if(trial.Trail.Count>TrialWaypointLimit||graph.Previous[reached].Length>1||exits.Length!=1||trial.Trail.Contains(reached)||
      graph.Points[reached].Movement is not ("walk" or "lock" or "slow" or "try"))trial=null;
   else trial.Trail.Add(reached);
  }
  if(graph.Points[reached].Movement=="try"&&exits.Length>1){
   trial=new Trial(reached);Stage=TrialExit(trial);
  }else Stage=Finished?reached:ChooseExit(reached);
  if(advances||wasTrying||trial!=null){progressTarget=Stage;RefreshRecoveryWindow();}
  return new(reached,rejoined,Finished);
 }
 private int ChooseExit(int point){double roll=Math.Clamp(random(),0,1)*100,sum=0;for(int i=0;i<graph.Next[point].Length;i++){sum+=graph.Percent[point][i];if(roll<sum)return graph.Next[point][i];}return graph.Next[point][^1];}
 public static double[] Redistribute(double[] current,int selected,double percent){
  if(current.Length<2||selected<0||selected>=current.Length||!double.IsFinite(percent)||percent<1||percent>101-current.Length)throw new ArgumentException("Leave at least 1% for each other exit.");
  var result=new double[current.Length];result[selected]=percent;
  double remainder=100-percent-(current.Length-1),total=current.Where((_,i)=>i!=selected).Sum(v=>Math.Max(0,v-1));
  for(int i=0;i<result.Length;i++)if(i!=selected)result[i]=1+remainder*(total>0?Math.Max(0,current[i]-1)/total:1.0/(current.Length-1));return result;
 } public bool TryBacktrack(float x,float y,float z,int lookback,float rejoin,float height,out int anchor){
  anchor=-1;if(trial!=null)return false;double best=double.MaxValue;foreach(int i in history.TakeLast(Math.Clamp(lookback,0,BackwardPointLimit)).Distinct()){if(!CanRejoin(i)||attempted.Contains(i)||Near(i,x,y,z,rejoin,height))continue;var p=graph.Points[i];double d=Math.Pow(p.X-x,2)+Math.Pow(p.Y-y,2)+4*Math.Pow(p.Z-z,2);if(d<best){anchor=i;best=d;}}
  if(anchor<0){RecoveryAnchor=-1;return false;}attempted.Add(anchor);RecoveryAnchor=anchor;Finished=false;return true;
 }
 public void ResetAttempts()=>attempted.Clear();
}
