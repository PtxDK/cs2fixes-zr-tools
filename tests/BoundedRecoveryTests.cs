using BotNav;
using Nvm.Routes;

public static class BoundedRecoveryTests
{
    public static void Run(Action<bool, string> check)
    {
        var lane = Enumerable.Range(0, 12).Select(i => new GraphPoint(150 * i, 0, 0)).ToArray();
        int Passed(GraphPoint[] p, float x, int[][] paths)
        {
            var g = new RouteGraph(p, paths);
            return SwimmingSteering.PassedTarget(g, new GraphCursor(g, 0), x, 0, 10);
        }
        var line = new[] { Enumerable.Range(0, 12).ToArray() };
        check(
            Passed(lane, 604, line) == 4 && Passed(lane, 250, line) == -1 && Passed(lane, 1640, line) == -1,
            "swimmer can recover locally after passing a distant target within eight edges"
        );
        check(
            Passed(lane, 604, new[] { line[0], new[] { 1, 10 } }) == -1,
            "swim recovery respects junction choices"
        );
        foreach (
            string action in new[]
            {
                "attack",
                "ladder",
                "jump",
                "wait",
                "stack",
                "crouch",
                "ride",
                "try",
                "lock",
            }
        )
        {
            var guarded = lane.ToArray();
            guarded[2] = guarded[2] with
            {
                Movement = action,
                LadderYaw = action == "ladder" ? 90 : null,
                Attack = action == "attack" ? new AttackTarget(310, 0, 40) : null,
            };
            check(Passed(guarded, 604, line) == -1, "swim recovery never skips " + action);
        }
        check(
            TraversalRecovery.CarryOverLift(1, 150, 18, -200, -170, false)
                && !TraversalRecovery.CarryOverLift(1, 150, 18, -200, -170, true),
            "damaging lift maintains forward input only in the air"
        );
        check(
            !TraversalRecovery.CarryOverLift(4, 150, 18, -200, -170, false)
                && !TraversalRecovery.CarryOverLift(1, 48, 18, -200, -170, false)
                && !TraversalRecovery.CarryOverLift(1, 150, 18, -500, -170, false),
            "lift carry expires and ignores ordinary jumps and distant targets"
        );
        var lip = new GraphPoint(0, 0, 384);
        var below = new GraphPoint(175, 0, 0);
        check(
            TraversalRecovery.WalkOff(lip, below, 10, 4, 382)
                && !TraversalRecovery.WalkOff(lip, below, 110, 4, 382),
            "walk drop only from the actual ledge"
        );
        check(
            !TraversalRecovery.WalkOff(lip with { Movement = "wait" }, below, 0, 0, 384)
                && !TraversalRecovery.WalkOff(lip, below with { X = 8 }, 0, 0, 384)
                && !TraversalRecovery.WalkOff(lip, below with { Z = -200 }, 0, 0, 384),
            "drop approach rejects waits, vertical rides and deep pits"
        );
        var split = RouteGraph.Parse(
            """{"version":2,"map":"sample","points":[{"x":0,"y":0,"z":64,"movement":"jump"},{"x":20,"y":0,"z":120},{"x":20,"y":0,"z":0},{"x":80,"y":0,"z":0,"win":true}],"routes":[{"id":"a","points":[0,1]},{"id":"b","points":[2,3]}]}""",
            "sample"
        );
        check(
            TraversalRecovery.AdjacentStart(split, new GraphCursor(split, 0), 0, 0, 0) == 2
                && TraversalRecovery.AdjacentStart(split, new GraphCursor(split, 1), 20, 0, 0) == 2,
            "grounded below stranded endpoint can enter immediate independent start"
        );
        check(
            TraversalRecovery.AdjacentStart(split, new GraphCursor(split, 1), 20, 0, 120) < 0
                && TraversalRecovery.AdjacentStart(split, new GraphCursor(split, 3), 20, 0, 0) < 0,
            "adjacent start rejects wrong floor and WIN"
        );
        var begin = new GraphPoint(0, 0, 0);
        var distant = new GraphPoint(0, 1140, 0);
        check(
            TraversalRecovery.LongLane(begin, distant, 12, 100, 2)
                && !TraversalRecovery.LongLane(begin, distant, 100, 100, 2),
            "long walk keeps direct control within the recorded corridor"
        );
        check(
            !TraversalRecovery.LongLane(begin, distant, 0, 800, 0)
                && !TraversalRecovery.LongLane(begin, distant, 0, -80, 0)
                && !TraversalRecovery.LongLane(begin, distant with { Z = 50 }, 0, 80, 0)
                && !TraversalRecovery.LongLane(begin, distant with { Movement = "jump" }, 0, 80, 0),
            "long walk preserves corner, near, raised and jump behavior"
        );
        var sideBox = new GraphPoint(0, -120, 58, "crouch");
        var lipJump = new GraphPoint(0, 0, 0, "jump");
        check(
            RouteJump.BoxSettle(lipJump, sideBox, -255, 8) > 0
                && RouteJump.BoxSettle(lipJump, sideBox, -40, -240) == 0,
            "sideways run-in to a raised box gets a short turn before takeoff"
        );
        check(
            RouteJump.BoxSettle(lipJump, sideBox with { Movement = "walk" }, 240, 0) == 0
                && RouteJump.BoxSettle(lipJump, sideBox with { Y = -60 }, 240, 0) == 0,
            "ordinary jumps and short box jumps retain instant takeoff"
        );
        check(
            RouteJump.BoxSettle(lipJump, sideBox, 0, -70) > 0
                && RouteJump.BoxSettle(lipJump, sideBox with { Movement = "jump", Y = -75 }, 0, -70) > 0
                && RouteJump.BoxSettle(lipJump, sideBox, 0, -240) == 0,
            "a slow exit from a crawl gets a run-up before climbing a box"
        );
        var stepUp = new GraphPoint(90, 0, 42, "jump");
        check(
            RouteJump.TakeoffRadius(lipJump, stepUp, 40) == 24
                && RouteJump.TakeoffRadius(lipJump, stepUp, 0) == 8
                && RouteJump.TakeoffRadius(lipJump, stepUp with { X = 300 }, 42) == 8
                && RouteJump.TakeoffRadius(null, stepUp, 42) == 8,
            "only a reached, close raised jump step accepts a slightly offset launch"
        );
        check(
            RouteJump.BoxSettle(lipJump, sideBox with { Y = -44 }, 0, 0) > 0
                && RouteJump.BoxSettle(lipJump, sideBox with { Y = -44 }, 0, -80) == 0,
            "release duck before a stationary launch at a low opening, keep moving hops immediate"
        );
        check(
            RouteCrouch.OpeningOffset(.2f, .2f) == null
                && RouteCrouch.OpeningOffset(.25f, .25f) == 0
                && RouteCrouch.OpeningOffset(.25f, .75f) == 8
                && RouteCrouch.OpeningOffset(.75f, .25f) == -8,
            "reject narrow gaps and center the probe between the two inside faces"
        );
        CheckObstacleRecovery(check);
        var bend = new RouteGraph(
            new[] { new GraphPoint(-200, 0, 0), new GraphPoint(0, 0, 0), new GraphPoint(0, 200, 0) },
            new[] { new[] { 0, 1, 2 } }
        );
        bool Turn(float start, float y, float z, bool visible = true) =>
            new GraphCursor(bend, 1)
                .Observe(36, y, 0, 128, 64, 32, accessible: _ => visible, previous: (start, y, z))
                ?.Point == 1;
        check(
            Turn(-36, 10, 0)
                && !Turn(-36, 25, 0)
                && !Turn(-110, 5, 0)
                && !Turn(-36, 0, 48)
                && !Turn(-36, 0, 0, false),
            "only a local, visible, level walk through the corner counts between samples"
        );
        var ledges = new[]
        {
            new GraphPoint(0, 0, 0, "jump"),
            new GraphPoint(0, 120, 60, "crouch"),
            new GraphPoint(0, 200, 60, "jump"),
            new GraphPoint(0, 320, 96),
            new GraphPoint(0, 460, 96, "jump"),
        };
        var dropped = new GraphCursor(new RouteGraph(ledges, new[] { new[] { 0, 1, 2, 3, 4 } }), 4);
        check(
            dropped.LowerBoxRunUp(45, 470, 0, _ => true) == 0
                && dropped.LowerBoxRunUp(45, 470, 0, _ => false) == -1,
            "box chain returns to a clear takeoff after falling to the floor"
        );
        ledges[2] = ledges[2] with { Movement = "wait" };
        check(
            new GraphCursor(new RouteGraph(ledges, new[] { new[] { 0, 1, 2, 3, 4 } }), 4).LowerBoxRunUp(
                0,
                450,
                0,
                _ => true
            ) == -1,
            "box recovery never crosses a wait"
        );
        check(
            LadderExitSteering.StalledBelowDeck("walk", 78, 0, 1)
                && !LadderExitSteering.StalledBelowDeck("crouch", 78, 0, 1),
            "side probe never intervenes in crouched ladder exits"
        );
        check(
            !LadderExitSteering.StalledBelowDeck("walk", 78, 160, 1)
                && !LadderExitSteering.StalledBelowDeck("walk", 35, 0, 1),
            "active climbs and normal dismounts retain control"
        );
        var dock = new GraphPoint(0, 0, 45);
        var boat = new GraphPoint(128, 0, 0, "ride");
        check(
            RouteWait.AtDock(dock, boat, new GraphPoint(128, 800, 0), 10, 0, 45)
                && !RouteWait.AtDock(dock, boat, new GraphPoint(128, 0, 800), 10, 0, 45),
            "dock wait skips vertical elevators"
        );
        check(
            !RouteWait.AtDock(dock, boat, new GraphPoint(128, 800, 0), 100, 0, 0)
                && !RouteWait.AtDock(
                    dock,
                    boat with
                    {
                        Movement = "walk",
                    },
                    new GraphPoint(128, 800, 0),
                    10,
                    0,
                    45
                ),
            "dock wait is limited to the designated shore before a ride"
        );
        var climbOut = new[]
        {
            new GraphPoint(0, 0, -80),
            new GraphPoint(100, 0, 50, "ladder", 0),
            new GraphPoint(120, 0, 120, "jump"),
            new GraphPoint(170, 0, 180, "jump"),
        };
        var swimGraph = new RouteGraph(climbOut, new[] { new[] { 0, 1, 2, 3 } });
        check(
            SwimmingSteering.PreviousMount(swimGraph, new GraphCursor(swimGraph, 3), 200, 0, 0) == 1,
            "missed raised chain can return to last ladder within swimming range"
        );
        check(
            SwimmingSteering.PreviousMount(swimGraph, new GraphCursor(swimGraph, 3), 600, 0, 0) < 0
                && SwimmingSteering.PreviousMount(swimGraph, new GraphCursor(swimGraph, 3), 200, 0, 120) < 0,
            "swim mount rejects distant and reachable goals"
        );
        var landed = new GraphPoint(0, 0, 60, "crouch");
        var run = new GraphPoint(0, 52, 60, "jump");
        check(
            RouteCrouch.StandForTakeoff(landed, run, 0, 0, 60)
                && !RouteCrouch.StandForTakeoff(landed, run, 0, 0, 0),
            "stand for same-level takeoff only after reaching the platform"
        );
        check(
            !RouteCrouch.StandForTakeoff(landed, landed, 0, 0, 60)
                && !RouteCrouch.StandForTakeoff(landed, run with { Y = 400 }, 0, 0, 60),
            "keep duck in a crawl and on distant approaches"
        );
        check(
            RouteJump.BoxSettle(lipJump, sideBox, -240, 120) > RouteJump.BoxSettle(lipJump, sideBox, -240, 0),
            "extra ground time only when entering a sharp box turn while moving away"
        );
        var takeoff = new GraphPoint(0, 0, 0, "jump");
        var platform = new GraphPoint(135, 0, 0);
        check(
            RouteJump.PrecisionTurn(takeoff, platform, new GraphPoint(120, 85, 0))
                && !RouteJump.PrecisionTurn(takeoff, platform, new GraphPoint(220, 0, 0)),
            "precision steering only on sharp turns"
        );
        check(
            !RouteJump.PrecisionTurn(
                takeoff,
                platform with
                {
                    Movement = "crouch",
                },
                new GraphPoint(120, 85, 0)
            ) && !RouteJump.PrecisionTurn(takeoff, new GraphPoint(230, 0, 0), new GraphPoint(230, 85, 0)),
            "box and long jumps keep full forward speed"
        );
        check(
            RouteJump.Brake(.3f, 56, 275, 50, 45)
                && !RouteJump.Brake(.3f, 125, 275, 50, 45)
                && !RouteJump.Brake(.3f, 0, 50, 50, 45),
            "brake on projected overshoot without reversing"
        );
        check(
            !RouteJump.Brake(.05f, 50, 300, 20, 240) && !RouteJump.Brake(.7f, -60, 275, -12, -280),
            "no braking at launch or below target"
        );
        check(
            !LadderExitSteering.CanDismount(790, 824) && !LadderExitSteering.CanDismount(814, 824),
            "crouch ladder exit keeps climbing when still below the pipe floor"
        );
        check(
            LadderExitSteering.CanDismount(824, 824) && LadderExitSteering.CanDismount(826, 824),
            "pipe-height exit can start without descending first"
        );
        var rightExit = LadderExitSteering.SideDirection(16, 6, -90);
        var leftExit = LadderExitSteering.SideDirection(-30, 6, -90);
        check(
            rightExit.X > .99f && MathF.Abs(rightExit.Y) < .01f && leftExit.X < -.99f,
            "pipe exit follows landing side along ladder plane, rather than turning away from the face"
        );
        check(
            !LadderExitSteering.OnExitSurface(false, false, 824, 824, 30)
                && !LadderExitSteering.OnExitSurface(true, false, 824, 824, 30),
            "pipe handoff waits for physical walking and ground contact"
        );
        check(
            LadderExitSteering.OnExitSurface(true, true, 824, 824, 30)
                && !LadderExitSteering.OnExitSurface(true, true, 712, 824, 30),
            "only reaching the new surface finishes the side-slide exit"
        );
        check(
            TraversalRecovery.DropHeight(136)
                && !TraversalRecovery.DropHeight(16)
                && !TraversalRecovery.DropHeight(600),
            "fast drop accepts the demonstrated floor gap but rejects tiny steps and unbounded falls"
        );
        var failed = new FailedApproachWatch();
        check(
            !failed.Observe(0, true, 0, 0, 0) && !failed.Observe(5.9f, true, 0, 0, 0),
            "failed crawl gets time to attempt before backoff"
        );
        check(
            failed.Observe(6, true, 0, 0, 0) && !failed.Observe(7, true, 0, 0, 0),
            "failed approach issues a bounded retry with cooldown"
        );
        check(
            !failed.Observe(8, false, 0, 0, 0) && !failed.Observe(14, true, 0, 0, 0),
            "intentional interaction or ineligible movement resets failure retry"
        );
        check(!failed.Observe(15, true, 30, 0, 0), "physical progress resets failed approach timer");
        var backGraph = new RouteGraph(
            Enumerable.Range(0, 12).Select(i => new GraphPoint(i * 40, 0, 0)).ToArray(),
            new[] { Enumerable.Range(0, 12).ToArray() }
        );
        var backCursor = new GraphCursor(backGraph, 10);
        var retry = TraversalRecovery.RetryApproaches(backGraph, backCursor, 400, 0, 0);
        check(
            retry.Length > 0 && retry.All(i => i >= 2 && i < 10),
            "failed approach only retries connected predecessors inside the eight-point cap"
        );
        check(
            TraversalRecovery.RetryApproaches(backGraph, backCursor, 400, 0, 100).Length == 0,
            "failure backoff never chooses a point on a different floor"
        );
        check(
            !LadderApproachSteering.LeftApproach(false, 145, 0)
                && !LadderApproachSteering.LeftApproach(false, 300, 1),
            "ladder mount accepts the initial approach corridor"
        );
        check(
            LadderApproachSteering.LeftApproach(true, 145, .1f)
                && LadderApproachSteering.LeftApproach(false, 145, 2),
            "detached and timed out ladders release control"
        );
        var fall = new FallLandingWatch();
        check(
            !fall.Observe(0, 600, true, 0)
                && !fall.Observe(.25f, 460, false, 140)
                && !fall.Observe(.5f, 300, false, 300)
                && !fall.Observe(.75f, 60, true, 540),
            "slow physics drop waits for a settled landing"
        );
        check(
            fall.Observe(1.25f, 60, true, 540)
                && !fall.Observe(1.5f, 60, true, 540)
                && !fall.Observe(14, 60, true, 540),
            "fall recovery probes are bounded and expire"
        );
        fall.Reset();
        fall.Observe(0, 100, true, 500);
        check(!fall.Observe(1, 60, true, 540), "ordinary step near high target does not reseed");
        var branches = new RouteGraph(
            new GraphPoint[]
            {
                new(0, 0, 0),
                new(0, 0, 300),
                new(30, 0, 300),
                new(32, 0, 0),
                new(100, 0, 0),
                new(10, 0, 0, "wait"),
                new(15, 0, 0),
                new(0, 0, 0),
                new(30, 0, 75),
                new(240, 0, 0),
            },
            new[] { new[] { 0, 1, 2 }, new[] { 3, 4, 2 }, new[] { 5, 6, 2 }, new[] { 8, 2 }, new[] { 9, 2 } }
        );
        check(
            TraversalRecovery
                .FallEntrances(branches, new GraphCursor(branches, 1), 0, 0, 0)
                .SequenceEqual(new[] { 3, 4 }),
            "fall finds local independent entrances without skipping waits or returning to old ancestors"
        );
        check(
            !TraversalRecovery.FallEntrances(branches, new GraphCursor(branches, 1), 0, 0, 290).Any(),
            "same height traversal stays on its branch"
        );
        var jumpWatch = new PositionJumpWatch();
        check(
            !jumpWatch.Observe(0, 0, 0, 0) && !jumpWatch.Observe(.25f, 60, 0, 0),
            "ordinary running does not reseed routes"
        );
        check(
            jumpWatch.Observe(.5f, 1000, 0, 0),
            "large external position jump invalidates stale route state"
        );
        check(
            !jumpWatch.Observe(.75f, 1060, 0, 0),
            "post-jump normal movement does not repeatedly reset routing"
        );
        var localGraph = new RouteGraph(
            new[]
            {
                new GraphPoint(0, 0, 0),
                new GraphPoint(1000, 0, 60, "crouch"),
                new GraphPoint(1020, 0, 0, "crouch"),
                new GraphPoint(1040, 0, 0, "attack", Attack: new AttackTarget(1040, 0, 40, "func_button")),
            },
            new[] { new[] { 0, 1, 2, 3 } }
        );
        check(
            TraversalRecovery.NearbyAfterJump(localGraph, 1000, 0, 0) == 2,
            "post-jump reanchor selects reachable local height instead of elevated box or attack station"
        );
        check(
            TraversalRecovery.NearbyAfterJump(localGraph, 5000, 0, 0) == -1,
            "position jump with no nearby route waits rather than targeting a distant waypoint"
        );
        var stepsA = TraversalRecovery.LocalCrawlSteps(0, 120, 0);
        var stepsB = TraversalRecovery.LocalCrawlSteps(0, 120, 1);
        check(
            stepsA[0].X == -stepsB[0].X
                && stepsA[0].Y > 0
                && stepsA.All(v => v.X * v.X + v.Y * v.Y <= 34 * 34),
            "short crawl probes alternate lateral preference"
        );
        check(
            TraversalRecovery.LocalCrawlSteps(0, 10, 1).Length == 0,
            "avoid sideways oscillation at crawl destination"
        );
        var offsets = TraversalRecovery.CrawlOffsets(0, 100);
        check(
            offsets.Length == 6
                && offsets.Any(p => p.X < 0)
                && offsets.Any(p => p.X > 0)
                && offsets.All(p => Math.Abs(p.X) <= 72 && p.Y == 0),
            "crawl alignment probes both sides within a bounded local radius"
        );
        var pipeGraph = new RouteGraph(
            new[]
            {
                new GraphPoint(0, 0, 760, "ladder", -90),
                new GraphPoint(16, 6, 824, "crouch"),
                new GraphPoint(12, 68, 824, "crouch"),
            },
            new[] { new[] { 0, 1, 2 } }
        );
        check(
            TraversalRecovery.PipeExit(pipeGraph, 1, 0, 0, -90) == 2,
            "ladder exits toward pipe continuation instead of hugging the first overhead marker"
        );
        check(
            TraversalRecovery.PipeExit(pipeGraph, 2, 0, 0, -90) == 2,
            "missing safe continuation retains original landing marker"
        );
        var points = Enumerable.Range(0, 32).Select(i => new GraphPoint(i * 200, 0, 0)).ToArray();
        var graph = new RouteGraph(points, new[] { Enumerable.Range(0, 32).ToArray() });
        var cursor = new GraphCursor(graph, 0);
        for (int i = 0; i <= 20; i++)
            cursor.Observe(i * 200, 0, 0, 20, 20, 20);
        check(
            cursor.ProgressTarget == 21 && cursor.CanRejoin(13) && !cursor.CanRejoin(12),
            "backward window allows eight prior edges and rejects the ninth"
        );
        check(cursor.RecoverAt(13), "recovery can choose oldest permitted point");
        cursor.Observe(2600, 0, 0, 20, 20, 20);
        check(
            cursor.Stage == 14 && cursor.ProgressTarget == 21 && !cursor.RecoverAt(12),
            "repeated retreat cannot shift high-water progress or expand backward window"
        );
        cursor.Observe(10000, 0, 0, 20, 20, 20);
        check(
            cursor.Observe(2400, 0, 0, 20, 20, 20) == null && cursor.Stage == 14,
            "incidental proximity cannot bypass the backward cap"
        );
        int ground = GroundRouteRejoin.Select(graph, 2400, 0, 0, cursor.CanRejoin);
        check(ground >= 13, "ground rejoin obeys the same window instead of resetting the cursor");
        cursor.Observe(5600, 0, 0, 20, 20, 20);
        check(
            cursor.Stage == 29 && cursor.ProgressTarget == 29,
            "later forward point remains eligible after an eight-point retreat"
        );
        check(
            !cursor.CanRejoin(20) && cursor.CanRejoin(21),
            "forward skip updates the window using graph distance rather than visit count"
        );
        check(
            !cursor.RecoverAt(20) && cursor.RecoverAt(21),
            "oversized explicit lookback is clamped to eight points"
        );
        var seeded = new GraphCursor(graph, 21);
        check(
            !seeded.CanRejoin(12) && seeded.CanRejoin(13),
            "fresh cursor also bounds previously unvisited ancestors"
        );
        check(
            RouteAttack.ReturnAnchorLost(0, -4400, 848, 319, 214, -6)
                && !RouteAttack.ReturnAnchorLost(350, 214, -6, 319, 214, -6),
            "remote stale attack station is abandoned while normal nearby attack approach remains valid"
        );
        var cutGraph = new RouteGraph(
            Enumerable.Range(0, 7).Select(i => new GraphPoint(i * 100, 0, 0)).ToArray(),
            new[] { new[] { 0, 1, 2, 3 }, new[] { 4, 1, 5, 6 } }
        );
        var cut = RouteDeletion.Disconnect(cutGraph, new[] { new[] { 0, 1, 2, 3 }, new[] { 4, 1, 5, 6 } }, 1);
        var cutResult = new RouteGraph(
            cut.KeptPoints.Select(i => cutGraph.Points[i]).ToArray(),
            cut.Segments.Select(s => s.Points)
        );
        check(
            cut.KeptPoints.SequenceEqual(new[] { 0, 2, 3, 4, 5, 6 }) && cut.Segments.Length == 4,
            "delete-all removes only aimed junction and splits every passing route"
        );
        check(
            cutResult.Next[0].Length == 0 && cutResult.Next[3].Length == 0,
            "former incoming paths are not reconnected to any outgoing branch"
        );
        check(
            cutResult.Next[1].SequenceEqual(new[] { 2 }) && cutResult.Next[4].SequenceEqual(new[] { 5 }),
            "route sections beyond deleted junction keep their existing connections"
        );
        check(
            cut.ChangedSources.OrderBy(i => i).SequenceEqual(new[] { 0, 4 }),
            "only incoming sources need their outgoing weights reset after cutting a junction"
        );
        var repeated = RouteDeletion.Disconnect(cutGraph, new[] { new[] { 0, 1, 2, 1, 3 } }, 1);
        check(
            repeated.Segments.Length == 3 && repeated.Segments[1].Points.SequenceEqual(new[] { 1 }),
            "all occurrences of repeated junction are cut, including singleton middle segment"
        );
        var singleGraph = new RouteGraph(new[] { new GraphPoint(0, 0, 0) }, new[] { new[] { 0 } });
        var empty = RouteDeletion.Disconnect(singleGraph, new[] { new[] { 0 } }, 0);
        check(
            empty.KeptPoints.Length == 0 && empty.Segments.Length == 0,
            "delete-all handles the map's last point without saving empty routes"
        );
        check(
            !cut.Segments[0].KeepsOriginalEnd && cut.Segments[1].KeepsOriginalEnd,
            "cut prefix reopens for editing while surviving original suffix keeps its endpoint state"
        );
    }

    private static void CheckObstacleRecovery(Action<bool, string> check)
    {
        var path = new[] { new[] { 0, 1, 2 } };
        var jump = new GraphPoint(0, 0, 0, "jump");
        var lip = new GraphPoint(120, 0, 58);
        var next = new GraphPoint(228, 0, 58);
        RouteGraph Landing(GraphPoint exit) => new(new[] { jump, lip, exit }, path);
        var steps = Landing(next with { Z = 90 });
        check(
            RouteCrouch.IsBoxLanding(steps, 1)
                && RouteCrouch.IsBoxLanding(Landing(next with { Movement = "crouch" }), 1)
                && !RouteCrouch.IsBoxLanding(Landing(next), 1),
            "only chained heights and crawl entrances narrow a walk landing"
        );
        check(
            RouteCrouch.SteerLanding(steps, 1, 0, true)
                && RouteCrouch.SteerLanding(steps, 2, 58, false)
                && !RouteCrouch.SteerLanding(steps, 2, 90, true),
            "compensate drift on both steps, never on a level walk"
        );
        var cursor = new GraphCursor(steps, 1);
        check(
            cursor.Observe(115, 0, 0, 128, 64, 32) == null
                && cursor.TargetIndex == 1
                && cursor.Observe(115, 0, 58, 128, 64, 32)?.Point == 1,
            "do not count the floor as a raised step"
        );
        check(
            RouteCrouch.IsUpperStep(steps, 2)
                && cursor.Observe(196, 0, 58, 128, 64, 32) == null
                && cursor.Observe(196, 0, 90, 128, 64, 32)?.Point == 2,
            "the bot must also climb the upper step"
        );
        var ladder = new GraphPoint(0, 0, 10, "ladder", LadderYaw: 90);
        var dismount = new GraphPoint(56, 0, 48, "crouch");
        var exitPath = new RouteGraph(new[] { ladder, dismount, next }, path);
        var climb = new GraphCursor(exitPath, 0);
        climb.Observe(0, 0, 10, 20, 20, 20, true);
        check(
            !climb.AcceptLadderLanding(24, 0, 24)
                && !climb.AcceptLadderLanding(0, 0, 48)
                && climb.AcceptLadderLanding(24, 0, 48)
                && climb.TargetIndex == 2
                && !climb.AcceptLadderLanding(24, 0, 48),
            "a side landing must be near the exit at deck height and advances exactly once"
        );
        check(
            RouteTerrain.SteerAgainstDrift(0, 0, 4, 0) == null
                && RouteTerrain.SteerAgainstDrift(80, 0, 0, 160) is { X: 1, Y: -1 }
                && RouteTerrain.SteerAgainstDrift(0, 80, -160, 0) is { X: 1, Y: 1 },
            "landing compensation counters drift in the local travel frame"
        );
        check(
            RouteCrouch.Align(1, 0, 40, 4, 0, 80) == (1, 0)
                && RouteCrouch.Align(0, -1, 50, -40, 0, 0) == (6, -1)
                && RouteCrouch.Align(0, -1, -50, -40, 0, 0) == (-6, -1),
            "crawl approaches brake sideways motion and keep forward input"
        );
    }
}
