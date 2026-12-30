using BotNav;
using Nvm.Routes;

public static class BoundedRecoveryTests
{
    public static void Run(Action<bool, string> check)
    {
        check(
            LadderApproachSteering.Centering(32, 500, 0, 1) == 0
                && LadderApproachSteering.Centering(80, 5, 0, 1) == -.65f
                && LadderApproachSteering.Centering(-48, 25, 0, 1) == .5f
                && LadderApproachSteering.Centering(200, 48, 1, 0) == .5f,
            "a vertical climb corrects sideways drift, independent of the ladder facing"
        );
        var turn = TravelView.Step(0, 30, 90, 90, 1f / 64);
        check(
            turn.Yaw is > 5 and < 6
                && turn.Pitch is > 27 and < 28
                && Math.Abs(turn.Forward * turn.Forward + turn.Left * turn.Left - 1) < .001f
                && turn.Left > .99f
                && turn.Buttons == 512,
            "a turn changes the view gradually without delaying the world-space move"
        );
        check(
            TravelView.Step(179, 0, -179, -179, .02f) is { Yaw: -179, Buttons: 8 }
                && TravelView.Step(0, 0, 0, -90, .02f) is { Yaw: 0, Buttons: 1024 },
            "wrap across the yaw boundary and keep drift corrections separate from aim"
        );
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
            TraversalRecovery.LongLane(begin, distant, 12, 100, 2, 48)
                && !TraversalRecovery.LongLane(begin, distant, 100, 100, 2, 48),
            "long walk keeps direct control within the recorded corridor"
        );
        check(
            !TraversalRecovery.LongLane(begin, distant, 0, 800, 0, 48)
                && !TraversalRecovery.LongLane(begin, distant, 0, -80, 0, 48)
                && !TraversalRecovery.LongLane(begin, distant with { Z = 50 }, 0, 80, 0, 48)
                && !TraversalRecovery.LongLane(begin, distant with { Movement = "jump" }, 0, 80, 0, 48),
            "long walk preserves corner, near, raised and jump behavior"
        );
        check(
            TraversalRecovery.LongLane(begin, distant, 10, -122, 0, 128)
                && !TraversalRecovery.LongLane(begin, distant, 10, -140, 0, 128)
                && !TraversalRecovery.LongLane(begin, distant, 100, -122, 0, 128),
            "long lane control spans the arrival radius without widening the route"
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
        var top = new GraphPoint(90, 110, 75);
        bool StepExit(GraphPoint start, GraphPoint end) =>
            RouteJump.StepExit(new RouteGraph(new[] { start, stepUp, end }, new[] { new[] { 0, 1, 2 } }), 2);
        check(
            StepExit(lipJump, top)
                && !StepExit(lipJump, top with { Z = 42 })
                && !StepExit(lipJump, top with { Y = 260 })
                && !StepExit(lipJump with { Movement = "walk" }, top),
            "only a nearby raised walk landing after successive jumps needs step alignment"
        );
        check(
            RouteJump.ShortChain(lipJump, stepUp)
                && !RouteJump.ShortChain(lipJump, stepUp with { X = 154 })
                && !RouteJump.ShortChain(lipJump, stepUp with { Z = 110 }),
            "release forward on landing between consecutive reachable jump steps"
        );
        check(
            RouteJump.RetryStep(lipJump, stepUp, 45, 20, 1)
                && !RouteJump.RetryStep(lipJump, stepUp, 45, 20, 42)
                && !RouteJump.RetryStep(lipJump, stepUp, 45, 20, -90)
                && !RouteJump.RetryStep(lipJump, stepUp, 0, 0, 1)
                && !RouteJump.RetryStep(lipJump with { Movement = "walk" }, stepUp, 45, 20, 1),
            "a missed short jump retries only within reach from the lower step"
        );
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
            LadderExitSteering.DeckAhead(5, 18, 90)
                && LadderExitSteering.DeckAhead(-20, 1, -180)
                && !LadderExitSteering.DeckAhead(-5, -12, 90)
                && !LadderExitSteering.DeckAhead(0, 22, 0)
                && !LadderExitSteering.DeckAhead(3, 0, 0),
            "walk off the ladder toward a deck ahead, never back or sideways to a passed marker"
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
        var local = RideAnchor.Rotate(12, 31, -90);
        var world = RideAnchor.Rotate(local.X, local.Y, 90);
        check(
            Math.Abs(world.X - 12) < .001 && Math.Abs(world.Y - 31) < .001,
            "platform-local offset survives a change of yaw"
        );
        var anchor = new RideAnchor("func_movelinear", "test_car", 4, -8, 12);
        var draft = new SavedRouteDraft(
            2,
            "test",
            new()
            {
                new(0, 0, 0, 0, 0, default, "wait"),
                new(64, 0, 0, 0, 0, default, "ride", Ride: anchor),
                new(80, 0, 192, 0, 0, default),
            },
            new() { new("main", new() { 0, 1, 2 }) }
        );
        var json = System.Text.Json.JsonSerializer.Serialize(draft, SavedRouteDraft.Json);
        var parsed = SavedRouteDraft.Parse(json, "test");
        check(
            parsed.BuildGraph().Points[1].Ride == anchor && parsed.Points[1].X == 64,
            "RIDE persists its local attachment and original boarding position"
        );
        var stops = parsed.BuildGraph().Points;
        check(
            !RouteWait.ReadyToProbe(stops[0], stops[1])
                && !RouteWait.ReadyToProbe(stops[1], stops[2])
                && RouteWait.ReadyToProbe(stops[1], stops[1])
                && RouteWait.ReadyToProbe(stops[2], stops[2])
                && RouteWait.ReadyToProbe(stops[0], stops[2]),
            "boarding cannot reuse its own projected position as the exit"
        );
        parsed.Points[1] = parsed.Points[1] with { Movement = "walk" };
        check(
            parsed.BuildGraph().Points[1].Ride == null,
            "a non-ride point cannot steer toward stale mover metadata"
        );
        var leftDoor = new GraphPoint(
            0,
            0,
            0,
            "attack",
            Attack: new AttackTarget(50, 0, 48, "func_breakable", "left")
        );
        var rightDoor = new GraphPoint(
            0,
            45,
            0,
            "attack",
            Attack: new AttackTarget(50, 45, 48, "func_breakable", "right")
        );
        check(
            RouteAttack.AdjacentPanels(leftDoor, rightDoor)
                && !RouteAttack.AdjacentPanels(leftDoor, leftDoor)
                && !RouteAttack.AdjacentPanels(
                    leftDoor,
                    rightDoor with
                    {
                        Attack = new AttackTarget(50, 45, 48, "func_button", "switch"),
                    }
                ),
            "only different adjacent breakable panels may be attacked in parallel"
        );
        var rejoin = new GraphCursor(
            new RouteGraph(
                new[]
                {
                    new GraphPoint(0, 0, 0, "ladder", 0),
                    new GraphPoint(36, 0, 96),
                    new GraphPoint(56, 0, 160, "ladder", 0),
                },
                new[] { new[] { 0, 1, 2 } }
            ),
            0
        );
        check(
            rejoin.RecoverAt(1)
                && !rejoin.AcceptLadderLanding(35, 0, 50)
                && rejoin.AcceptLadderLanding(35, 0, 96)
                && rejoin.TargetIndex == 2,
            "ground rejoin on a ladder lip consumes the landing only at the correct height"
        );
        var car = new GraphPoint(0, 0, 0, "ride");
        check(
            RouteWait.Returning(car, new GraphPoint(0, 0, 200), 0, 0, -12)
                && !RouteWait.Returning(car, new GraphPoint(0, 0, 200), 0, 0, 12)
                && RouteWait.Returning(car, new GraphPoint(200, 0, 0), -12, 0, 0)
                && !RouteWait.Returning(car, new GraphPoint(200, 0, 0), 0, 0, 0),
            "board a moving car on the outgoing leg or at rest, including horizontal trips"
        );
        var stairs = new[]
        {
            new GraphPoint(0, 0, 208),
            new GraphPoint(95, 0, 180),
            new GraphPoint(250, 0, 112, "ride"),
            new GraphPoint(520, 0, 0),
        };
        var slope = new RouteGraph(stairs, new[] { new[] { 0, 1, 2, 3 } });
        var passenger = new GraphCursor(slope, 0);
        check(
            RouteWait.DescendingRide(slope, 0) == 2 && RouteWait.DescendingRide(slope, 2) == 2,
            "a train can carry the walk markers before a descending ride away from their saved positions"
        );
        var outbound = new RouteGraph(
            stairs.Append(new GraphPoint(850, 0, -80)).ToArray(),
            new[] { new[] { 0, 1, 2, 3, 4 } }
        );
        var jumper = new GraphCursor(outbound, 0);
        jumper.LeaveDeck(2, jumpingPastExit: true);
        check(
            jumper.LastReached == 3 && jumper.TargetIndex == 4,
            "a jump past a missing exit step continues forward"
        );
        passenger.LeaveDeck(2);
        check(
            passenger.LastReached == 2 && passenger.TargetIndex == 3,
            "disembarking resumes with the exit still to reach"
        );
        check(
            RouteWait.DescendingRide(
                new RouteGraph(stairs, new[] { new[] { 0, 1, 2, 3 }, new[] { 1, 3 } }),
                0
            ) < 0,
            "deck guidance cannot choose a branch"
        );
        foreach (var action in new[] { "jump", "attack", "wait", "ladder", "crouch", "stack" })
        {
            var changed = stairs.ToArray();
            changed[1] = changed[1] with
            {
                Movement = action,
                Attack = action == "attack" ? new AttackTarget(90, 0, 180) : null,
                LadderYaw = action == "ladder" ? 0 : null,
            };
            check(
                RouteWait.DescendingRide(new RouteGraph(changed, new[] { new[] { 0, 1, 2, 3 } }), 0) < 0,
                "deck guidance preserves " + action
            );
        }

        var dock = new GraphPoint(0, 0, 45);
        var boat = new GraphPoint(128, 0, 0, "ride");
        var deck = boat with { Ride = new RideAnchor("func_tracktrain", "deck", 0, 0, 0) };
        var jumpEdge = new GraphPoint(0, 0, 0, "jump");
        check(
            RouteJump.LevelLanding(jumpEdge, new GraphPoint(160, 0, 16))
                && !RouteJump.LevelLanding(jumpEdge, new GraphPoint(65, 0, 0))
                && !RouteJump.LevelLanding(jumpEdge, new GraphPoint(160, 0, -80))
                && !RouteJump.LevelLanding(jumpEdge, new GraphPoint(160, 0, 0, "ladder")),
            "steer a full jump toward a level landing without pulling back on short steps or drops"
        );
        var upperWalk = new GraphPoint(180, 0, 18);
        check(
            RouteJump.RunningAcross(jumpEdge, upperWalk, 4, -16, 200, 0)
                && RouteJump.RunningAcross(jumpEdge, new GraphPoint(0, -180, 18), 16, -4, 0, -230)
                && !RouteJump.RunningAcross(jumpEdge, upperWalk, 12, 0, 230, 0)
                && !RouteJump.RunningAcross(jumpEdge, upperWalk, 0, 21, 230, 0)
                && !RouteJump.RunningAcross(jumpEdge, upperWalk, 4, 15, -230, 0)
                && !RouteJump.RunningAcross(jumpEdge, upperWalk with { Movement = "ladder" }, 4, 16, 220, 0),
            "allow lateral drift only while running across a level gap takeoff line"
        );
        var stairGraph = new RouteGraph(
            new[] { lipJump, stepUp, top, upperWalk },
            new[] { new[] { 0, 1, 2, 3 } }
        );
        var stairCursor = new GraphCursor(stairGraph, 0);
        check(
            stairCursor.ObserveStepExit(top.X, top.Y, stepUp.Z, _ => true) == null
                && stairCursor.ObserveStepExit(top.X, top.Y, top.Z, _ => false) == null
                && stairCursor.ObserveStepExit(top.X + 30, top.Y, top.Z, _ => true) == null
                && stairCursor.ObserveStepExit(top.X, top.Y, top.Z, _ => true)?.Point == 2
                && stairCursor.TargetIndex == 3,
            "accept a completed flight only on the visible upper step"
        );
        var forkedSteps = new RouteGraph(
            new[] { lipJump, stepUp, top, upperWalk },
            new[] { new[] { 0, 1, 2 }, new[] { 1, 3 } }
        );
        check(
            new GraphCursor(forkedSteps, 0).ObserveStepExit(top.X, top.Y, top.Z, _ => true) == null,
            "never skip a branch on a rising jump chain"
        );
        var rung = new GraphPoint(135, 0, 45, "ladder");
        check(
            RouteJump.LadderLanding(jumpEdge, rung)
                && !RouteJump.LadderLanding(jumpEdge, rung with { Z = -48 })
                && !RouteJump.LadderLanding(jumpEdge, rung with { X = 24 })
                && RouteJump.BoxSettle(jumpEdge, rung, 30, 180) > 0
                && RouteJump.BoxSettle(jumpEdge, rung, 150, 135) == 0
                && RouteJump.BoxSettle(jumpEdge, rung, -150, 135) > 0,
            "a jump across a gap into a ladder aligns before takeoff and yields on contact"
        );
        var hop = new GraphPoint(110, 0, 16, "jump");
        check(
            RouteJump.BoxSettle(jumpEdge, hop, 30, 0) > 0 && RouteJump.BoxSettle(jumpEdge, hop, 170, 0) == 0,
            "a slow bot can build forward speed on a shallow chain without delaying running jumps"
        );
        var quay = new GraphPoint(128, 1200, 0);
        check(
            RouteWait.CarriedFromDock(deck, quay, 140, 320, 8, 8)
                && !RouteWait.CarriedFromDock(deck, quay, 140, 320, 8, 9)
                && !RouteWait.CarriedFromDock(deck, quay, 140, 320, 0, 0)
                && !RouteWait.CarriedFromDock(deck, quay, 140, 90, 8, 8)
                && !RouteWait.CarriedFromDock(deck, quay, 140, -320, 8, 8)
                && !RouteWait.CarriedFromDock(boat, quay, 140, 320, 8, 8)
                && !RouteWait.CarriedFromDock(deck, quay with { Y = 40 }, 140, 320, 8, 8)
                && !RouteWait.CarriedFromDock(deck, quay with { Movement = "jump" }, 140, 320, 8, 8),
            "only passengers carried toward a distant walk exit on the assigned deck advance from WAIT to RIDE"
        );
        check(
            RouteWait.AtLanding(deck, quay, 200, 1200, 150)
                && RouteWait.AtLanding(deck, quay, 200, 1200, -50)
                && !RouteWait.AtLanding(deck, quay, 200, 1200, -56)
                && !RouteWait.AtLanding(deck, quay, 200, 900, 55)
                && !RouteWait.AtLanding(deck, quay, 200, 1200, 180)
                && !RouteWait.AtLanding(deck, quay with { Movement = "jump" }, 200, 1200, 55)
                && !RouteWait.AtLanding(boat, quay, 200, 1200, 55),
            "only an attached transport near its lower walk exit can disembark across a gap"
        );
        check(
            RouteWait.AtBerth(deck, deck, quay, 0, 0, 48)
                && RouteWait.AtBerth(deck, deck, quay, 0, 0, -36)
                && !RouteWait.AtBerth(deck, deck with { Y = 40 }, quay, 0, 0, 48)
                && !RouteWait.AtBerth(deck, deck, deck with { Z = 600 }, 0, 0, 48)
                && !RouteWait.AtBerth(boat, boat, quay, 0, 0, 48),
            "only a bound horizontal transport at its berth can bridge a small boarding gap"
        );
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
        var deep = SwimmingSteering.Mount(0, 40, 165, 90);
        var approach = SwimmingSteering.Mount(0, 40, 60, 90);
        var contact = SwimmingSteering.Mount(0, 0, 50, 0);
        check(
            deep.Y < -.9f
                && deep.Up > 0
                && approach.Y > .9f
                && approach.Up > 0
                && contact.X > .9f
                && contact.Up == 0,
            "surface in front of the ladder before approaching and release jump on contact"
        );
        var climbOut = new[]
        {
            new GraphPoint(0, 0, -80),
            new GraphPoint(100, 0, 50, "ladder", 0),
            new GraphPoint(120, 0, 120, "jump"),
            new GraphPoint(170, 0, 180, "jump"),
        };
        var swimGraph = new RouteGraph(climbOut, new[] { new[] { 0, 1, 2, 3 } });
        var rungs = new RouteGraph(
            new[] { climbOut[0], climbOut[1], climbOut[1] with { Z = 150 } },
            new[] { new[] { 0, 1, 2 } }
        );
        check(
            SwimmingSteering.ApproachLadder(swimGraph, 1, 150 * 150, 200)
                && !SwimmingSteering.ApproachLadder(rungs, 1, 150 * 150, 200)
                && !SwimmingSteering.ApproachLadder(rungs, 2, 60 * 60, 200)
                && SwimmingSteering.ApproachLadder(rungs, 1, 60 * 60, 72)
                && !SwimmingSteering.ApproachLadder(rungs, 1, 60 * 60, -72)
                && SwimmingSteering.Mount(-48, 0, 72, 0) is { X: < 0, Up: < 0 },
            "use the recorded chain from depth and correct overshoot at the ladder face"
        );
        check(
            SwimmingSteering.PreviousMount(rungs, new GraphCursor(rungs, 2), 104, 0, 0) == 1
                && SwimmingSteering.PreviousMount(rungs, new GraphCursor(rungs, 2), 104, 0, 38) == -1
                && SwimmingSteering.PreviousMount(rungs, new GraphCursor(rungs, 2), 104, 0, -180) == -1,
            "a swimmer below an upper rung retries a reachable mount on the same ladder"
        );
        check(
            SwimmingSteering.PreviousMount(swimGraph, new GraphCursor(swimGraph, 3), 200, 0, 0) == 1,
            "missed raised chain can return to last ladder within swimming range"
        );
        check(
            SwimmingSteering.PreviousMount(swimGraph, new GraphCursor(swimGraph, 3), 600, 0, 0) < 0
                && SwimmingSteering.PreviousMount(swimGraph, new GraphCursor(swimGraph, 3), 200, 0, 120) < 0,
            "swim mount rejects distant and reachable goals"
        );
        var merged = new RouteGraph(climbOut, new[] { new[] { 0, 1, 3 }, new[] { 2, 3 } });
        var swimmer = new GraphCursor(merged, 1);
        swimmer.Observe(100, 0, 50, 16, 16, 8);
        check(
            SwimmingSteering.PreviousMount(merged, swimmer, 180, 0, 0) == 1
                && SwimmingSteering.PreviousMount(merged, new GraphCursor(merged, 3), 180, 0, 0) < 0,
            "a merged landing can only recover to the ladder just climbed"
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
        var climb = new RouteGraph(
            new GraphPoint[]
            {
                new(0, 0, 0),
                new(60, 0, 0),
                new(200, 40, 120, "lock"),
                new(260, 90, 250, "lock"),
                new(60, 10, 0),
                new(95, 0, 0),
                new(0, 0, 0, "wait"),
            },
            new[] { new[] { 0, 1, 2, 3 }, new[] { 4, 5 }, new[] { 6, 1 } }
        );
        check(
            TraversalRecovery
                .LowerApproaches(climb, new GraphCursor(climb, 3), 58, 0, 0)
                .SequenceEqual(new[] { 1, 0 }),
            "stranded locked climb only rejoins nearby lower walks that lead back to its target"
        );
        check(
            !TraversalRecovery.LowerApproaches(climb, new GraphCursor(climb, 2), 58, 0, 0).Any()
                && !TraversalRecovery.LowerApproaches(climb, new GraphCursor(climb, 3), 500, 0, 0).Any(),
            "ordinary climbs and distant lower walks do not trigger recovery"
        );
        var lowerLock = new RouteGraph(
            new GraphPoint[] { new(0, 0, 0, "lock"), new(110, 0, 20, "lock"), new(460, 250, 610, "lock") },
            new[] { new[] { 0, 1, 2 } }
        );
        check(
            TraversalRecovery.LowerApproaches(lowerLock, new GraphCursor(lowerLock, 2), 23, -11, 12).First()
                == 0,
            "lower lock point can restart the climb after a fall"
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
        GraphCursor LandingCursor(string movement)
        {
            var graph = new RouteGraph(new[] { ladder, dismount with { Movement = movement }, next }, path);
            var cursor = new GraphCursor(graph, 0);
            cursor.Observe(0, 0, 10, 20, 20, 20, true);
            return cursor;
        }
        var mount = new RouteGraph(
            new[]
            {
                new GraphPoint(0, 0, 20),
                new GraphPoint(100, 0, 0),
                new GraphPoint(100, 10, 95, "ladder", 90),
            },
            new[] { new[] { 0, 1, 2 } }
        );
        var attached = new GraphCursor(mount, 1);
        check(
            !attached.FollowConnectedClimb(60, 0, 0)
                && attached.FollowConnectedClimb(101, 1, 0)
                && attached.TargetIndex == 2,
            "a connected climb can begin on the walk marker at its foot"
        );
        var deck = LandingCursor("walk");
        check(
            !deck.AcceptLadderLanding(24, 0, 48)
                && !deck.AcceptLadderLanding(52, 0, 37)
                && deck.AcceptLadderLanding(52, 0, 47)
                && deck.TargetIndex == 2
                && !deck.AcceptLadderLanding(52, 0, 47),
            "a brief walk landing advances once inside the deck footprint"
        );
        check(
            !LandingCursor("jump").AcceptLadderLanding(56, 0, 48),
            "landing on a takeoff still requires the jump action"
        );
        check(
            RouteTerrain.RisingWalk(new(0, 0, 0), new(30, 300, 150))
                && !RouteTerrain.RisingWalk(new(0, 0, 0), new(10, 30, 150))
                && !RouteTerrain.RisingWalk(new(0, 0, 0), new(0, 300, 55))
                && !RouteTerrain.RisingWalk(new(0, 0, 0), new(0, 300, -130))
                && !RouteTerrain.RisingWalk(new(0, 0, 0, "ladder"), new(0, 300, 130))
                && !RouteTerrain.RisingWalk(new(0, 0, 0), new(0, 300, 130, "jump")),
            "only tall, walkable grades between walking points use uphill steering"
        );
        var rampGraph = new RouteGraph(
            new GraphPoint[] { new(0, 0, 0), new(0, 300, 150), new(0, 450, 162), new(0, 560, 175) },
            new[] { new[] { 0, 1, 2, 3 } }
        );
        check(
            RouteTerrain.OnRise(rampGraph, 0, 1, 0)
                && RouteTerrain.OnRise(rampGraph, 1, 2, 103)
                && !RouteTerrain.OnRise(rampGraph, 1, 2, 133)
                && !RouteTerrain.OnRise(rampGraph, 2, 3, 111)
                && !RouteTerrain.OnRise(rampGraph, 0, 2, 0),
            "an early arrival keeps uphill steering only across the crest"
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
