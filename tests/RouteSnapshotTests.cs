using Nvm.Routes;
using System.Text.Json;
public static class RouteSnapshotTests {
 public static void Run(Action<bool,string> check){
  check(RouteJump.Toggle("walk")=="jump"&&RouteJump.Toggle("jump")=="slow"&&RouteJump.Toggle("slow")=="walk","jump point toggles without topology changes");
  check(RouteJump.Toggle("ladder")=="jump","re-click can replace a ladder movement type with jump");
  check(RouteJump.CanReach(20,0,2,true)&&!RouteJump.CanReach(40,0,0,true)&&!RouteJump.CanReach(0,0,30,true)&&!RouteJump.CanReach(0,0,0,false),"jump takeoff requires close grounded contact");
  check(RouteJump.Toggle("crouch")=="jump","existing crouch point can be explicitly converted into a jump point");
  check(RouteJump.Toggle("attack")=="jump","re-click can replace an attack movement type with jump");
  var slowGraph=new RouteGraph(new[]{new GraphPoint(0,0,0),new GraphPoint(100,0,0,"slow"),new GraphPoint(200,0,0)},new[]{new[]{0,1,2}});
  check(!RouteSlow.Required(slowGraph,0,1,false,49,0,0)&&RouteSlow.Required(slowGraph,0,1,false,50,0,0),"slow zone begins at incoming midpoint");
  check(RouteSlow.Required(slowGraph,1,2,false,150,0,0)&&!RouteSlow.Required(slowGraph,1,2,false,151,0,0),"slow zone ends at outgoing midpoint");
  check(RouteSlow.Required(slowGraph,0,1,false,90,0,0)&&RouteSlow.Required(slowGraph,1,2,false,90,0,0),"early waypoint arrival keeps slow input continuous");
  check(!RouteSlow.Required(slowGraph,1,2,true,100,0,0),"completed route releases slow input");
  check(RouteSlow.Required(slowGraph,-1,1,false,80,0,0)&&!RouteSlow.Required(slowGraph,-1,1,false,20,0,0),"spawn selects incoming slow leg without cursor history");
  var slope=new RouteGraph(new[]{new GraphPoint(0,0,0),new GraphPoint(0,0,100,"slow"),new GraphPoint(100,0,100)},new[]{new[]{0,1,2}});
  check(!RouteSlow.Required(slope,0,1,false,0,0,49)&&RouteSlow.Required(slope,0,1,false,0,0,51),"slow midpoint supports vertical and sloping segments");
  var split=new RouteGraph(new[]{new GraphPoint(0,0,0,"slow"),new GraphPoint(100,0,0),new GraphPoint(0,200,0)},new[]{new[]{0,1},new[]{0,2}});
  check(RouteSlow.Required(split,0,2,false,0,90,0)&&!RouteSlow.Required(split,0,2,false,0,110,0),"junction slow zone follows chosen outgoing branch");
  check(RouteSlow.Marker(0,0,0,0).Length==2,"slow marker uses two short bars");
  var direct=new BotNav.DirectApproachWatch();
  check(!direct.Observe(0,1,0,0,0)&&!direct.Observe(1.9f,1,0,0,0),"direct fallback waits before overriding native navigation");
  check(direct.Observe(2,1,10,0,0),"two seconds in the same small area enables checked direct fallback");
  check(!direct.Observe(3,1,30,0,0)&&!direct.Observe(4.9f,1,30,0,0),"leaving the area resets the direct fallback delay");
  check(!direct.Observe(5,2,30,0,0),"new route target gets a fresh native navigation attempt");
  var liftGraph=new RouteGraph(new[]{new GraphPoint(0,0,339),new GraphPoint(10,25,852),new GraphPoint(0,160,852)},new[]{new[]{0,1,2}});
  var liftCursor=new GraphCursor(liftGraph,0);
  check(liftCursor.IsVerticalBoarding(0)&&!liftCursor.IsVerticalBoarding(1),"captured elevator point pair identifies the boarding waypoint");
  check(liftCursor.Observe(100,0,337,128,64,128)==null&&liftCursor.TargetIndex==0,"elevator boarding cannot be consumed while bot is still outside the car");
  check(liftCursor.Observe(10,0,337,128,64,128)?.Point==0&&liftCursor.TargetIndex==1,"physically entering elevator accepts boarding point");
  var dir=RouteJump.Direction(0,-100);check(dir is {} d&&d.X==0&&d.Y==-1&&RouteJump.Direction(0,0)==null,"jump follows outgoing edge direction");
  check(RouteJump.HoldForward(1,2,3,false)&&RouteJump.HoldForward(2.5f,2,3,true)&&!RouteJump.HoldForward(2.5f,2,3,false)&&!RouteJump.HoldForward(3,2,3,true),"forward held throughout flight with hard timeout");
  var jumpGraph=new RouteGraph(new[]{new GraphPoint(0,0,0,"jump"),new GraphPoint(150,0,0)},new[]{new[]{0,1}});
  var cursor=new GraphCursor(jumpGraph,0);check(cursor.Observe(70,0,0,128,64,128)==null&&cursor.Stage==0,"jump takeoff cannot be skipped by overlapping next point radius");
  check(cursor.Observe(20,0,0,128,64,128)?.Point==0&&cursor.Stage==1,"jump takeoff advances along selected edge at close range");
  check(RouteJump.Marker(0,0,0,0).Length==3,"jump marker has raised upward arrow");
  check(!RouteJump.UseCrouch(false,0)&&RouteJump.UseCrouch(false,1)&&!RouteJump.UseCrouch(false,2)&&RouteJump.UseCrouch(true,2),"recovery alternates crouch by cycle even after side movement resets attempt count");
  check(!BotNav.SwimmingSteering.Active(.1f,1,false,true)&&BotNav.SwimmingSteering.Active(.8f,2,false,true),"swimming steering ignores shallow water and activates at swim depth");
  check(!BotNav.SwimmingSteering.Active(1,3,true,true)&&!BotNav.SwimmingSteering.Active(1,3,false,false),"swim inputs cannot override freeze or ladder movement");
  var swim=BotNav.SwimmingSteering.Calculate(300,400,70);check(MathF.Abs(swim.X-.6f)<.001f&&MathF.Abs(swim.Y-.8f)<.001f&&swim.Up==1,"swim steers forward and ascends toward a higher waypoint");
  check(BotNav.SwimmingSteering.Calculate(0,0,-80).Up==-1&&BotNav.SwimmingSteering.Calculate(100,0,20).Up==0,"swim supports deeper points without forcing upward motion on level routes");
  check(BotNav.SwimmingSteering.Calculate(0,0,0)==new BotNav.SwimDirection(0,0,0),"swim waypoint coincidence produces no invalid direction");
  check(!RouteJump.RaisedCrouch(18)&&RouteJump.RaisedCrouch(60)&&!RouteJump.RaisedCrouch(100),"box jump requires a reachable raised crouch destination");
  check(!RouteJump.DuckDuring(1.02f,1,2,RouteJump.BoxDuckDelay)&&RouteJump.DuckDuring(1.04f,1,2,RouteJump.BoxDuckDelay),"planned box jump ducks shortly after takeoff instead of 120 ms late");
  check(!RouteJump.DuckDuring(2,1,2,RouteJump.BoxDuckDelay),"jump duck releases at its deadline");
  check(RouteJump.FailedRaisedLanding(956,896,true)&&!RouteJump.FailedRaisedLanding(956,950,true)&&!RouteJump.FailedRaisedLanding(956,896,false),"failed box jump retries only once grounded below the landing");
  var retryGraph=new RouteGraph(new[]{new GraphPoint(0,0,0,"jump"),new GraphPoint(80,0,60,"crouch"),new GraphPoint(160,0,60)},new[]{new[]{0,1,2}});
  var retryCursor=new GraphCursor(retryGraph,0);retryCursor.Observe(0,0,0,24,24,24);
  check(retryCursor.RecoverAt(0)&&retryCursor.TargetIndex==0,"failed box landing can recover its connected takeoff");
  check(retryCursor.Observe(0,0,0,24,24,24)?.Point==0&&retryCursor.TargetIndex==1,"replaying takeoff reconnects the original raised landing");
  check(RouteJump.RunUpSeconds==.3f,"planned jump holds forward for 300 ms before takeoff");
  check(BotNav.BreakableObstacle.Eligible("func_breakable",100,true)&&BotNav.BreakableObstacle.Eligible("func_physbox",999999,true)&&BotNav.BreakableObstacle.Eligible("prop_physics_multiplayer",50,true),"damageable brush and prop blockers receive attacks");
  check(!BotNav.BreakableObstacle.Eligible("player",100,true)&&!BotNav.BreakableObstacle.Eligible("worldspawn",100,true)&&!BotNav.BreakableObstacle.Eligible("prop_door_rotating",100,true),"players world and ordinary doors are not treated as breakables");
  check(!BotNav.BreakableObstacle.Eligible("func_breakable",0,true)&&!BotNav.BreakableObstacle.Eligible("prop_dynamic",100,false),"destroyed and invulnerable blockers stop forced attacks");
  check(BotNav.BreakableObstacle.Fresh(1,.5f)&&!BotNav.BreakableObstacle.Fresh(1,.3f)&&!BotNav.BreakableObstacle.Fresh(float.NaN,0),"attack input expires when obstacle checks stop");
  check(BotNav.BreakableObstacle.Forward(80)&&!BotNav.BreakableObstacle.Forward(20),"attack approaches knife range then stops pushing");
  string root=Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,"../../../../examples/routes"));
  foreach(string path in Directory.GetFiles(root,"*.draft.json")){
   using var json=JsonDocument.Parse(File.ReadAllText(path));string map=json.RootElement.GetProperty("map").GetString()!;
   var graph=RouteGraph.Parse(File.ReadAllText(path),map);
   check(graph.Points.Length>0&&json.RootElement.GetProperty("routes").EnumerateArray().All(r=>r.GetProperty("points").GetArrayLength()>0),"published live route validates: "+map+" ("+graph.Points.Length+" points)");
  }
 }
}
