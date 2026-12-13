using Nvm.Routes;
using BotNav;
public static class BoundedRecoveryTests {
 public static void Run(Action<bool,string> check){
  check(!LadderExitSteering.CanDismount(790,824)&&!LadderExitSteering.CanDismount(814,824),"crouch ladder exit keeps climbing when still below the pipe floor");
  check(LadderExitSteering.CanDismount(824,824)&&LadderExitSteering.CanDismount(826,824),"pipe-height exit can start without descending first");
  var rightExit=LadderExitSteering.SideDirection(16,6,-90);var leftExit=LadderExitSteering.SideDirection(-30,6,-90);
  check(rightExit.X>.99f&&MathF.Abs(rightExit.Y)<.01f&&leftExit.X<-.99f,"pipe exit follows landing side along ladder plane, rather than turning away from the face");
  check(!LadderExitSteering.OnExitSurface(false,false,824,824,30)&&!LadderExitSteering.OnExitSurface(true,false,824,824,30),"pipe handoff waits for physical walking and ground contact");
  check(LadderExitSteering.OnExitSurface(true,true,824,824,30)&&!LadderExitSteering.OnExitSurface(true,true,712,824,30),"only reaching the new surface finishes the side-slide exit");
  check(TraversalRecovery.DropHeight(136)&&!TraversalRecovery.DropHeight(16)&&!TraversalRecovery.DropHeight(600),"fast drop accepts the demonstrated floor gap but rejects tiny steps and unbounded falls");
  var jumpWatch=new PositionJumpWatch();
  check(!jumpWatch.Observe(0,0,0,0)&&!jumpWatch.Observe(.25f,60,0,0),"ordinary running does not reseed routes");
  check(jumpWatch.Observe(.5f,1000,0,0),"large external position jump invalidates stale route state");
  check(!jumpWatch.Observe(.75f,1060,0,0),"post-jump normal movement does not repeatedly reset routing");
  var localGraph=new RouteGraph(new[]{new GraphPoint(0,0,0),new GraphPoint(1000,0,60,"crouch"),new GraphPoint(1020,0,0,"crouch"),new GraphPoint(1040,0,0,"attack",Attack:new AttackTarget(1040,0,40,"func_button"))},new[]{new[]{0,1,2,3}});
  check(TraversalRecovery.NearbyAfterJump(localGraph,1000,0,0)==2,"post-jump reanchor selects reachable local height instead of elevated box or attack station");
  check(TraversalRecovery.NearbyAfterJump(localGraph,5000,0,0)==-1,"position jump with no nearby route waits rather than targeting a distant waypoint");
  var offsets=TraversalRecovery.CrawlOffsets(0,100);check(offsets.Length==6&&offsets.Any(p=>p.X<0)&&offsets.Any(p=>p.X>0)&&offsets.All(p=>Math.Abs(p.X)<=72&&p.Y==0),"crawl alignment probes both sides within a bounded local radius");
  var pipeGraph=new RouteGraph(new[]{new GraphPoint(0,0,760,"ladder",-90),new GraphPoint(16,6,824,"crouch"),new GraphPoint(12,68,824,"crouch")},new[]{new[]{0,1,2}});
  check(TraversalRecovery.PipeExit(pipeGraph,1,0,0,-90)==2,"ladder exits toward pipe continuation instead of hugging the first overhead marker");
  check(TraversalRecovery.PipeExit(pipeGraph,2,0,0,-90)==2,"missing safe continuation retains original landing marker");
  var points=Enumerable.Range(0,32).Select(i=>new GraphPoint(i*200,0,0)).ToArray();var graph=new RouteGraph(points,new[]{Enumerable.Range(0,32).ToArray()});var cursor=new GraphCursor(graph,0);
  for(int i=0;i<=20;i++)cursor.Observe(i*200,0,0,20,20,20);
  check(cursor.ProgressTarget==21&&cursor.CanRejoin(13)&&!cursor.CanRejoin(12),"backward window allows eight prior edges and rejects the ninth");
  check(cursor.RecoverAt(13),"recovery can choose oldest permitted point");cursor.Observe(2600,0,0,20,20,20);
  check(cursor.Stage==14&&cursor.ProgressTarget==21&&!cursor.RecoverAt(12),"repeated retreat cannot shift high-water progress or expand backward window");
  cursor.Observe(10000,0,0,20,20,20);check(cursor.Observe(2400,0,0,20,20,20)==null&&cursor.Stage==14,"incidental proximity cannot bypass the backward cap");
  int ground=GroundRouteRejoin.Select(graph,2400,0,0,cursor.CanRejoin);check(ground>=13,"ground rejoin obeys the same window instead of resetting the cursor");
  cursor.Observe(5600,0,0,20,20,20);check(cursor.Stage==29&&cursor.ProgressTarget==29,"later forward point remains eligible after an eight-point retreat");
  check(!cursor.CanRejoin(20)&&cursor.CanRejoin(21),"forward skip updates the window using graph distance rather than visit count");
  check(cursor.TryBacktrack(6400,0,0,100,20,20,out int anchor)&&anchor>=21,"oversized explicit lookback is clamped to eight points");
  var seeded=new GraphCursor(graph,21);check(!seeded.CanRejoin(12)&&seeded.CanRejoin(13),"fresh cursor also bounds previously unvisited ancestors");
  check(RouteAttack.ReturnAnchorLost(0,-4400,848,319,214,-6)&&!RouteAttack.ReturnAnchorLost(350,214,-6,319,214,-6),"remote stale attack station is abandoned while normal nearby attack approach remains valid");
  var cutGraph=new RouteGraph(Enumerable.Range(0,7).Select(i=>new GraphPoint(i*100,0,0)).ToArray(),new[]{new[]{0,1,2,3},new[]{4,1,5,6}});
  var cut=RouteDeletion.Disconnect(cutGraph,new[]{new[]{0,1,2,3},new[]{4,1,5,6}},1);var cutResult=new RouteGraph(cut.KeptPoints.Select(i=>cutGraph.Points[i]).ToArray(),cut.Segments.Select(s=>s.Points));
  check(cut.KeptPoints.SequenceEqual(new[]{0,2,3,4,5,6})&&cut.Segments.Length==4,"delete-all removes only aimed junction and splits every passing route");
  check(cutResult.Next[0].Length==0&&cutResult.Next[3].Length==0,"former incoming paths are not reconnected to any outgoing branch");
  check(cutResult.Next[1].SequenceEqual(new[]{2})&&cutResult.Next[4].SequenceEqual(new[]{5}),"route sections beyond deleted junction keep their existing connections");
  check(cut.ChangedSources.OrderBy(i=>i).SequenceEqual(new[]{0,4}),"only incoming sources need their outgoing weights reset after cutting a junction");
  var repeated=RouteDeletion.Disconnect(cutGraph,new[]{new[]{0,1,2,1,3}},1);check(repeated.Segments.Length==3&&repeated.Segments[1].Points.SequenceEqual(new[]{1}),"all occurrences of repeated junction are cut, including singleton middle segment");
  var singleGraph=new RouteGraph(new[]{new GraphPoint(0,0,0)},new[]{new[]{0}});var empty=RouteDeletion.Disconnect(singleGraph,new[]{new[]{0}},0);check(empty.KeptPoints.Length==0&&empty.Segments.Length==0,"delete-all handles the map's last point without saving empty routes");
  check(!cut.Segments[0].KeepsOriginalEnd&&cut.Segments[1].KeepsOriginalEnd,"cut prefix reopens for editing while surviving original suffix keeps its endpoint state");
 }
}
