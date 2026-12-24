public static class BotRespawnTests
{
    public static void Run(Action<bool, string> check)
    {
        var w = new BotNav.IdleRespawnWatch();
        check(
            !w.Observe(0, true, 0, 0, 0) && !w.Observe(9.9f, true, 0, 0, 0),
            "idle recovery waits ten continuous seconds"
        );
        check(
            !w.Observe(10, false, 0, 0, 0) && !w.Observe(20, true, 0, 0, 0),
            "combat, climbing, freezing or movement restarts idle delay"
        );
        check(
            !w.Observe(25, true, 25, 0, 0) && !w.Observe(34, true, 25, 0, 0),
            "position progress restarts idle delay"
        );
        check(w.Observe(35, true, 25, 0, 0), "sustained idle requests one respawn");
        check(
            !w.Observe(45, true, 25, 0, 0) && !w.Observe(94, true, 25, 0, 0),
            "respawn recovery has sixty second cooldown"
        );
        check(w.Observe(95, true, 25, 0, 0), "second recovery allowed after cooldown");
        check(!w.Observe(200, true, 25, 0, 0), "recovery stops after two attempts until next round");
        check(
            !BotNav.IdleRespawnWatch.IsLadderSegment(0, 2, 0, 4),
            "recorded ground spawn path ignores stale ladder value on START"
        );
        check(
            !BotNav.IdleRespawnWatch.IsLadderSegment(1, 2, 0, 4),
            "terminal traversal value does not imply a ladder"
        );
        check(
            BotNav.IdleRespawnWatch.IsLadderSegment(1, 4, 0, 4),
            "upcoming interior ladder traversal still blocks idle respawn"
        );
        check(
            BotNav.IdleRespawnWatch.IsLadderSegment(1, 4, 4, 0),
            "upcoming ladder segment type still blocks idle respawn"
        );
        check(
            BotNav.LowStepRecovery.CanWalkOver(true, true, true, true, false, 1, 17),
            "recorded Dark Souls 17-unit doorway sill chooses forward-only recovery"
        );
        check(
            !BotNav.LowStepRecovery.CanWalkOver(true, true, false, true, false, 1, 17),
            "closed blockade or overhead collision refuses step recovery"
        );
        check(
            !BotNav.LowStepRecovery.CanWalkOver(true, false, true, true, false, 1, 17),
            "no lift clearance refuses step recovery"
        );
        check(
            !BotNav.LowStepRecovery.CanWalkOver(true, true, true, false, false, 1, 17),
            "step recovery never drives toward unsupported ground"
        );
        check(
            !BotNav.LowStepRecovery.CanWalkOver(true, true, true, true, false, 1, 30),
            "large obstacle still uses normal jump recovery"
        );
        check(
            !BotNav.LowStepRecovery.CanWalkOver(true, true, true, true, false, .2f, 17),
            "steep support is not treated as a walkable sill"
        );
        check(
            !BotNav.LowStepRecovery.CanWalkOver(false, true, true, true, false, 1, 0),
            "flat clear route does not activate step input"
        );
        string routeJson =
            """{"version":2,"map":"test","points":[{"x":0,"y":0,"z":0},{"x":0,"y":0,"z":500,"movement":"ladder","ladderYaw":90},{"x":64,"y":0,"z":1000}],"routes":[{"id":"main","points":[0,1,2]}]}""";
        var graph = Nvm.Routes.RouteGraph.Parse(routeJson, "test");
        check(
            graph.Points[0].Movement == "walk"
                && graph.Points[1].Movement == "ladder"
                && graph.Points[1].LadderYaw == 90,
            "legacy walk defaults and explicit ladder facing survive parsing"
        );
        var cursor = new Nvm.Routes.GraphCursor(graph, 1);
        check(
            cursor.Observe(0, 0, 0, 128, 64, 128, true) == null && cursor.Stage == 1,
            "climb target cannot rejoin the bottom waypoint"
        );
        check(
            cursor.Observe(64, 0, 500, 128, 64, 128) == null,
            "ladder point needs close horizontal alignment"
        );
        check(
            cursor.Observe(0, 0, 468, 128, 64, 128) == null,
            "ladder point cannot be consumed below its climb height"
        );
        check(
            cursor.Observe(0, 0, 500, 128, 64, 128)?.Point == 1 && cursor.Stage == 2,
            "reaching ladder point continues toward saved landing"
        );
        var crossed = new Nvm.Routes.GraphCursor(graph, 1);
        check(
            crossed.Observe(0, 40, 470, 128, 64, 128, true) == null,
            "ladder height below marker is not consumed"
        );
        check(
            crossed.Observe(0, 40, 540, 128, 64, 128, true)?.Point == 1 && crossed.Stage == 2,
            "sampled climb crossing with real ladder offset advances marker"
        );
        var overrun = new Nvm.Routes.GraphCursor(graph, 1);
        check(
            overrun.Observe(0, 40, 1000, 128, 64, 128, true)?.Point == 1,
            "climb overrun cannot leave old middle marker below bot"
        );
        var otherLadder = new Nvm.Routes.GraphCursor(graph, 1);
        check(
            otherLadder.Observe(0, 100, 1000, 128, 64, 128, true) == null,
            "nearby other ladder cannot consume marker outside climb corridor"
        );
        check(
            Math.Abs(BotNav.LadderExitSteering.Turn(179, -179, .02f) - 181) < .001f,
            "ladder exit yaw takes short path across angle wrap"
        );
        check(
            Math.Abs(BotNav.LadderExitSteering.Turn(90, -90, .02f) - 90) <= 4.81f,
            "ladder exit turns at bounded rate instead of snapping"
        );
        var groundGraph = new Nvm.Routes.RouteGraph(
            new[]
            {
                new Nvm.Routes.GraphPoint(-5006, -9887, 299, "ladder", -180),
                new Nvm.Routes.GraphPoint(-5097, -9755, 506),
                new Nvm.Routes.GraphPoint(-5163.667f, -9821.073f, 129.459f),
                new Nvm.Routes.GraphPoint(-5099.7f, -9799.315f, 96.62f),
                new Nvm.Routes.GraphPoint(-5362, -9727, 128),
            },
            new[] { new[] { 2, 3, 0, 1 }, new[] { 4 } }
        );
        check(
            BotNav.GroundRouteRejoin.Select(groundGraph, -5362.12f, -9727.18f, 128.65f) == 2,
            "recorded trapped bot rejoins nearest escape route instead of elevated ladder or terminal point"
        );
        check(
            BotNav.GroundRouteRejoin.Select(groundGraph, 10000, 10000, 128) == -1,
            "ground recovery never selects a distant route"
        );
        check(
            BotNav.GroundRouteRejoin.Select(groundGraph, -5362, -9727, 1000) == -1,
            "ground recovery cannot select a route on another floor"
        );
        var groundCursor = new Nvm.Routes.GraphCursor(
            groundGraph,
            BotNav.GroundRouteRejoin.Select(groundGraph, -5163.667f, -9821.073f, 129.459f)
        );
        check(
            groundCursor.Observe(-5163.667f, -9821.073f, 129.459f, 128, 64, 128, false)?.Point == 2,
            "explicit ground recovery resets old ladder target to nearest escape-route entry"
        );
        var approachCursor = new Nvm.Routes.GraphCursor(groundGraph, 0);
        check(
            approachCursor.Observe(-5163.667f, -9821.073f, 129.459f, 128, 64, 128, false) == null,
            "overlapping ground contacts do not repeatedly interrupt ladder approach"
        );
        var attachedCursor = new Nvm.Routes.GraphCursor(groundGraph, 0);
        check(
            attachedCursor.Observe(-5163.667f, -9821.073f, 129.459f, 128, 64, 128, true) == null,
            "attached climbing bot does not rejoin the floor below"
        );
        check(
            BotNav.LadderExitSteering.AwaitLanding(true, false, true, false, false),
            "native ladder climb cannot consume landing waypoint before dismount"
        );
        check(
            BotNav.LadderExitSteering.AwaitLanding(true, true, false, true, false),
            "guided airborne exit waits for grounded landing"
        );
        check(
            !BotNav.LadderExitSteering.AwaitLanding(true, true, false, true, true),
            "grounded landing resumes route progression"
        );
        var wallGraph = new Nvm.Routes.RouteGraph(
            new[]
            {
                new Nvm.Routes.GraphPoint(0, 0, 0),
                new Nvm.Routes.GraphPoint(50, 0, 0),
                new Nvm.Routes.GraphPoint(100, 0, 0),
            },
            new[] { new[] { 0, 1, 2 } }
        );
        var wallCursor = new Nvm.Routes.GraphCursor(wallGraph, 1);
        check(
            wallCursor.Observe(0, 0, 0, 128, 64, 128, false, i => i != 1) == null && wallCursor.Stage == 1,
            "near waypoint behind wall cannot advance or pull route backward"
        );
        check(
            wallCursor.Observe(0, 0, 0, 128, 64, 128, false, _ => true)?.Point == 1,
            "waypoint can advance when its obstruction clears"
        );
        check(
            Math.Abs(BotNav.LadderApproachSteering.ContactYaw(0, 1, 0)) == 180,
            "reverse facing after attaching to opposite ladder face"
        );
        check(
            BotNav.LadderApproachSteering.ContactYaw(0, 0, -1) == 90,
            "correct perpendicular ladder contact"
        );
        check(
            BotNav.LadderApproachSteering.ContactYaw(5, -1, 0) == 5
                && BotNav.LadderApproachSteering.ContactYaw(90, 0, 0) == 90,
            "retain close or unknown ladder facing"
        );
        var leftApproach = BotNav.LadderApproachSteering.Calculate(74, 54, 90);
        check(
            leftApproach.Aligning && leftApproach.X > .9f && leftApproach.Y > 0,
            "bot left of upper ladder centers right before climbing"
        );
        var rightApproach = BotNav.LadderApproachSteering.Calculate(-74, 54, 90);
        check(rightApproach.Aligning && rightApproach.X < -.9f, "bot right of upper ladder centers left");
        var centered = BotNav.LadderApproachSteering.Calculate(3, 54, 90);
        check(!centered.Aligning && centered.Y > .99f, "aligned bot moves into the climbing face");
        check(
            BotNav.LadderApproachSteering.Calculate(74, 0, -180).ForwardGap < -12,
            "wrong-side approach cannot engage climbing control"
        );
        var mountGraph = new Nvm.Routes.RouteGraph(
            new[] { new Nvm.Routes.GraphPoint(0, 0, 0), new Nvm.Routes.GraphPoint(0, 54, 173, "ladder", 90) },
            new[] { new[] { 0, 1 } }
        );
        var mountCursor = new Nvm.Routes.GraphCursor(mountGraph, 0);
        check(
            mountCursor.Observe(-70, -50, 0, 128, 64, 128) == null,
            "ladder base cannot be skipped while bot is off to its side"
        );
        check(
            mountCursor.Observe(5, 10, 0, 128, 64, 128)?.Point == 0,
            "bot must reach within twenty-four units of ladder approach point"
        );
        var baseGraph = new Nvm.Routes.RouteGraph(
            new[]
            {
                new Nvm.Routes.GraphPoint(0, 0, 506),
                new Nvm.Routes.GraphPoint(0, 100, 679, "ladder", 90),
                new Nvm.Routes.GraphPoint(0, 100, 825, "ladder", 90),
            },
            new[] { new[] { 0, 1, 2 } }
        );
        check(
            BotNav.LadderApproachSteering.BaseHeight(baseGraph, 1) == 506,
            "ladder approach uses platform height instead of the high climb target"
        );
        check(
            BotNav.LadderApproachSteering.BaseHeight(baseGraph, 2) == 506,
            "later climb markers retain the original ladder base floor"
        );
        check(
            BotNav.LadderApproachSteering.BaseHeight(
                new Nvm.Routes.RouteGraph(
                    new[]
                    {
                        new Nvm.Routes.GraphPoint(0, 0, 1498),
                        new Nvm.Routes.GraphPoint(0, 100, 679, "ladder", 90),
                    },
                    new[] { new[] { 0, 1 } }
                ),
                1
            ) == null,
            "landing above a climb marker cannot be mistaken for its base"
        );
        try
        {
            Nvm.Routes.RouteGraph.Parse(routeJson.Replace("ladderYaw\":90", "ladderYaw\":null"), "test");
            throw new Exception("missing ladder facing accepted");
        }
        catch (InvalidOperationException)
        {
            check(true, "ladder instruction requires a finite saved facing");
        }
    }
}
