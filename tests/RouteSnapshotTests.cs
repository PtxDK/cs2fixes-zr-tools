using System.Text.Json;
using Nvm.Routes;

public static class RouteSnapshotTests
{
    public static void Run(Action<bool, string> check)
    {
        check(
            WaypointCycle.Next(WaypointAction.Walk) == WaypointAction.Jump
                && WaypointCycle.Next(WaypointAction.Jump) == WaypointAction.Slow
                && WaypointCycle.Next(WaypointAction.Slow) == WaypointAction.Wait
                && WaypointCycle.Next(WaypointAction.Wait) == WaypointAction.Stack
                && WaypointCycle.Next(WaypointAction.Stack) == WaypointAction.Ride
                && WaypointCycle.Next(WaypointAction.Ride) == WaypointAction.Crouch
                && WaypointCycle.Next(WaypointAction.Crouch) == WaypointAction.Lock
                && WaypointCycle.Next(WaypointAction.Lock) == WaypointAction.Try
                && WaypointCycle.Next(WaypointAction.Try) == WaypointAction.Branch,
            "jump point toggles without topology changes"
        );
        check(Nvm.ZRTools.RouteBeamText.Lines(RouteWait.Label("try"), 0, 0, 0, 0).Length == 10, "TRY label");
        var launch = new GraphPoint(0, 0, 0, "jump");
        var low = new GraphPoint(300, 0, -120);
        check(
            RouteJump.ShortChain(launch, new GraphPoint(146, 0, 0, "jump"))
                && !RouteJump.ShortChain(launch, new GraphPoint(146, 0, 0))
                && !RouteJump.ShortChain(launch, low),
            "short jump chains preserve ordinary jump run-up"
        );
        check(
            RouteJump.RetryFromStart(4, 5, 0, 1, 0) && !RouteJump.RetryFromStart(32, 0, 0, 1, 0),
            "do not turn back after moving through takeoff"
        );
        check(
            !RouteJump.RetryFromStart(0, 0, -160, 1, 0) && !RouteJump.RetryFromStart(0, 96, 0, 1, 0),
            "falls and deflections cannot force a stale jump retry"
        );
        foreach (string original in new[] { "jump", "crouch", "wait", "ladder", "attack" })
        {
            check(
                WaypointCycle.SavedMovement(WaypointAction.NewRoute, original) == "walk",
                "X does not carry hidden " + original
            );
            check(
                WaypointCycle.SavedMovement(WaypointAction.Branch, original) == original,
                "branch keeps source " + original
            );
        }
        GraphCursor Missing(string middle = "walk")
        {
            var nodes = new[]
            {
                new GraphPoint(0, 0, 0, "jump"),
                new GraphPoint(90, 0, 64),
                new GraphPoint(140, 0, 81, middle),
                new GraphPoint(230, 0, 0),
                new GraphPoint(320, 0, 0),
                new GraphPoint(390, 0, 0),
                new GraphPoint(480, 0, 0),
            };
            var cursor = new GraphCursor(
                new RouteGraph(nodes, new[] { Enumerable.Range(0, nodes.Length).ToArray() }),
                0
            );
            cursor.Observe(0, 0, 0, 8, 24, 8);
            return cursor;
        }
        var lost = Missing();
        check(
            lost.RedirectMissingLanding(i => i <= 2, i => i == 3)
                && lost.TargetIndex == 3
                && !lost.Finished
                && lost.LastReached == 0,
            "missing jump surfaces retarget without claiming arrival"
        );
        check(
            !Missing().RedirectMissingLanding(_ => false, _ => true)
                && !Missing().RedirectMissingLanding(_ => true, _ => false),
            "solid landing and blocked corridor preserve route"
        );
        check(!Missing().RedirectMissingLanding(_ => true, i => i == 6), "missing landing search is bounded");
        foreach (string m in new[] { "wait", "stack", "ride", "try", "lock", "crouch" })
            check(
                !Missing(m).RedirectMissingLanding(_ => true, i => i == 3),
                "missing landing cannot skip " + m
            );
        GraphCursor Box(string approach = "jump", string after = "walk")
        {
            var graph = new RouteGraph(
                new[]
                {
                    new GraphPoint(0, 0, 0, approach, approach == "ladder" ? 0 : null),
                    new GraphPoint(72, 0, 64, "crouch"),
                    new GraphPoint(
                        108,
                        0,
                        64,
                        after,
                        after == "ladder" ? 0 : null,
                        after == "attack" ? new AttackTarget(142, 0, 100, "func_breakable") : null
                    ),
                    new GraphPoint(160, 0, 0),
                    new GraphPoint(200, 0, 0),
                },
                new[] { new[] { 0, 1, 2, 3, 4 } }
            );
            var c = new GraphCursor(graph, 0);
            c.Observe(0, 0, 0, 8, 24, 8);
            return c;
        }
        var box = Box();
        check(
            box.RecoverAt(0)
                && box.RedirectMissingLanding(i => i == 1, i => i == 2)
                && box.TargetIndex == 2
                && box.LastReached == 0
                && box.RecoveryAnchor < 0,
            "missing jump crouch landing cancels takeoff retry without claiming arrival"
        );
        var two = Box();
        check(
            two.RedirectMissingLanding(i => i <= 2, i => i == 3) && two.TargetIndex == 3,
            "missing jump crouch and lip can redirect two points"
        );
        check(
            !Box().RedirectMissingLanding(_ => true, i => i == 4)
                && !Box().RedirectMissingLanding(_ => false, _ => true)
                && !Box().RedirectMissingLanding(i => i == 1, _ => false),
            "jump crouch requires missing support, a clear path and a near successor"
        );
        check(
            !Box("walk").RedirectMissingLanding(_ => true, _ => true)
                && !Box("ladder").RedirectMissingLanding(_ => true, _ => true),
            "ordinary crawls and ladder exits keep crouch"
        );
        foreach (var action in new[] { "ride", "wait", "stack", "attack", "try", "lock", "ladder", "crouch" })
            check(
                !Box(after: action).RedirectMissingLanding(_ => true, _ => true),
                "jump crouch cannot bypass " + action
            );
        var retryJump = Missing();
        retryJump.RecoverAt(0);
        check(
            retryJump.RedirectMissingLanding(i => i == 1, i => i == 2) && retryJump.TargetIndex == 2,
            "failed jump retry can redirect past vanished landing"
        );
        var stairs = new RouteGraph(
            new[]
            {
                new GraphPoint(0, 0, 0),
                new GraphPoint(110, 0, 0),
                new GraphPoint(150, 0, 56),
                new GraphPoint(240, 0, 130, "jump"),
            },
            new[] { new[] { 0, 1, 2, 3 } }
        );
        check(
            WaypointCycle.Next(WaypointAction.Jump, true) == WaypointAction.Attack
                && WaypointCycle.Next(WaypointAction.Attack) == WaypointAction.Slow
                && WaypointCycle.Next(WaypointAction.Jump) == WaypointAction.Slow,
            "contextual attack cycle"
        );
        foreach (string mid in new[] { "jump", "stack", "wait" })
        {
            var fallChain = new RouteGraph(
                new[]
                {
                    new GraphPoint(0, 0, 0),
                    new GraphPoint(100, 0, 120, mid),
                    new GraphPoint(230, 0, 120, "jump"),
                },
                new[] { new[] { 0, 1, 2 } }
            );
            check(
                new GraphCursor(fallChain, 2).LowerTakeoffApproach(15, 0, 0, _ => true)
                    == (mid == "jump" ? 0 : -1),
                "fall across " + mid
            );
        }
        var boxStart = new GraphPoint(0, 0, 0, "jump");
        var boxTop = new GraphPoint(120, 0, 60, "crouch");
        check(
            RouteCrouch.MissedBox(boxStart, boxTop, 75, 5, 0),
            "retry a missed box beyond the usual 24 unit cutoff"
        );
        check(!RouteCrouch.MissedBox(boxStart, boxTop, 80, 0, 59), "stay crouched after reaching the top");
        check(!RouteCrouch.MissedBox(boxStart, boxTop, 155, 0, 0), "do not turn around after crossing a box");
        check(
            !RouteCrouch.MissedBox(new GraphPoint(0, 0, 0, "ladder"), boxTop, 20, 0, 0),
            "leave ladder-to-pipe crouch alone"
        );
        check(
            !RouteCrouch.MissedBox(boxStart, new GraphPoint(120, 0, 4, "crouch"), 45, 0, 0),
            "preserve low passages"
        );
        check(
            BotNav.SwimmingSteering.WaterApproach(280, 120, 0, -90)
                && BotNav.SwimmingSteering.WaterApproach(350, 740, 80, -90),
            "surface swimmer can find a submerged approach beyond a route start"
        );
        check(
            !BotNav.SwimmingSteering.WaterApproach(80, 40, 0, -20)
                && !BotNav.SwimmingSteering.WaterApproach(220, 0, 0, 100)
                && !BotNav.SwimmingSteering.WaterApproach(250, 980, 0, 0),
            "reject low rises, overhead goals and distant water approaches"
        );
        check(
            BotNav.GroundRouteRejoin.LevelCost(80, 0, 0) < BotNav.GroundRouteRejoin.LevelCost(20, 0, 30),
            "prefer level path over closer raised waypoint"
        );
        check(
            !BotNav.GroundRouteRejoin.HighWalk("walk", 150, 3)
                && BotNav.GroundRouteRejoin.HighWalk("walk", 150, 4),
            "level fallback waits for stalled approach"
        );
        foreach (
            string m in new[] { "ladder", "jump", "crouch", "wait", "stack", "attack", "ride", "lock", "try" }
        )
            check(!BotNav.GroundRouteRejoin.HighWalk(m, 160, 20), "level fallback preserves " + m);
        var levelGraph = new RouteGraph(
            new[]
            {
                new GraphPoint(60, 0, 0),
                new GraphPoint(0, 0, 150),
                new GraphPoint(10, 0, 30),
                new GraphPoint(20, 0, 0, "jump"),
                new GraphPoint(15, 0, 0),
                new GraphPoint(40, 0, 0),
            },
            new[] { new[] { 0, 1, 2, 3, 4, 5 } }
        );
        check(
            BotNav
                .GroundRouteRejoin.NearbyWalks(levelGraph, new GraphCursor(levelGraph, 1), 0, 0, 0)
                .SequenceEqual(new[] { 0, 2 }),
            "rank level approaches and never bypass jump"
        );
        check(!RouteCrouch.MissedBox(boxStart, boxTop, 30, 130, 0), "avoid resetting an adjacent jump lane");
        var fallen = new GraphCursor(stairs, 3);
        check(
            fallen.LowerTakeoffApproach(120, 0, 0, _ => true) == 1,
            "fallen jumper can rejoin nearest connected lower approach"
        );
        check(
            fallen.LowerTakeoffApproach(120, 0, 0, _ => false) < 0
                && fallen.LowerTakeoffApproach(120, 0, 65, _ => true) < 0,
            "no rejoin through walls or on ordinary jump approach"
        );
        var forkGraph = new RouteGraph(
            new[]
            {
                new GraphPoint(0, 0, 0, "try"),
                new GraphPoint(128, 0, 0),
                new GraphPoint(256, 0, 0),
                new GraphPoint(0, 128, 0),
                new GraphPoint(256, 128, 0),
                new GraphPoint(512, 128, 0),
            },
            new[] { new[] { 0, 1, 2, 4, 5 }, new[] { 0, 3, 4, 5 } },
            new[] { (0, 1, 99d), (0, 3, 1d) }
        );
        var testFork = new GraphCursor(forkGraph, 0, () => 0);
        void Touch(int x, int y) => testFork.Observe(x, y, 0, 32, 32, 32);
        Touch(0, 0);
        Touch(128, 0);
        check(
            testFork.TargetIndex == 2 && testFork.TrialFork == 0,
            "TRY picks weighted first branch and records breadcrumb"
        );
        testFork.CheckTrial(0, 128, 0, 0, false);
        check(
            !testFork.CheckTrial(7, 128, 0, 0, true) && !testFork.CheckTrial(8, 128, 0, 0, false),
            "combat pauses trial"
        );
        check(
            !testFork.CheckTrial(13, 165, 0, 0, false) && !testFork.CheckTrial(18, 165, 0, 0, false),
            "progress resets trial clock"
        );
        check(
            testFork.CheckTrial(19, 165, 0, 0, false)
                && testFork.Returning
                && testFork.TargetIndex == 1
                && testFork.RouteLocked,
            "six seconds stalled turns back"
        );
        Touch(0, 128);
        check(testFork.TargetIndex == 1, "cannot jump to alternative while returning");
        Touch(128, 0);
        check(testFork.TargetIndex == 0, "return follows trail to junction");
        Touch(0, 0);
        check(
            testFork.TargetIndex == 3 && !testFork.Returning && testFork.ProgressTarget == 3,
            "TRY skips failed 99 percent branch"
        );
        Touch(0, 128);
        Touch(256, 128);
        check(testFork.TrialFork < 0 && testFork.TargetIndex == 5, "merge ends trial");
        GraphCursor StartTrial()
        {
            var c = new GraphCursor(forkGraph, 0, () => 0);
            c.Observe(0, 0, 0, 32, 32, 32);
            c.Observe(128, 0, 0, 32, 32, 32);
            c.CheckTrial(0, 128, 0, 0, false);
            return c;
        }
        var blocked = StartTrial();
        int probes = 0;
        bool Wall()
        {
            probes++;
            return true;
        }
        check(
            !blocked.CheckTrial(1.25f, 128, 0, 0, false, Wall)
                && !blocked.CheckTrial(1.5f, 128, 0, 0, false, Wall)
                && !blocked.CheckTrial(1.75f, 128, 0, 0, false, Wall)
                && probes == 1
                && blocked.CheckTrial(2, 128, 0, 0, false, Wall)
                && probes == 2
                && blocked.ReturningFromBlockage
                && blocked.TargetIndex == 1,
            "a persistent obstruction starts a physical return after two spaced checks"
        );
        blocked.CheckTrial(2.25f, 175, 0, 0, false, Wall);
        blocked.CheckTrial(5, 175, 0, 0, false, Wall);
        check(probes == 2 && blocked.Returning, "the way back never shortens its timeout");
        blocked.Observe(128, 0, 0, 32, 32, 32);
        blocked.Observe(0, 0, 0, 32, 32, 32);
        check(blocked.TargetIndex == 3, "early return still walks to the fork and chooses the other exit");
        var transient = StartTrial();
        check(
            !transient.CheckTrial(1.5f, 128, 0, 0, false, Wall)
                && !transient.CheckTrial(2, 128, 0, 0, false, () => false)
                && !transient.CheckTrial(2.5f, 128, 0, 0, false, Wall)
                && !transient.CheckTrial(3, 160, 0, 0, false, Wall)
                && !transient.CheckTrial(4.5f, 160, 0, 0, false, Wall)
                && !transient.CheckTrial(5, 160, 0, 0, true, Wall)
                && !transient.CheckTrial(6, 160, 0, 0, false, Wall)
                && !transient.CheckTrial(7.5f, 160, 0, 0, false, Wall)
                && !transient.CheckTrial(11, 160, 0, 0, false, Wall)
                && transient.CheckTrial(12, 160, 0, 0, false, () => false)
                && !transient.ReturningFromBlockage,
            "an opening, progress, combat or a sampling gap clears evidence and preserves normal timeout"
        );
        var longFork = new RouteGraph(
            Enumerable
                .Range(0, 24)
                .Select(i => new GraphPoint(i * 100, 0, 0, i == 0 ? "try" : "walk"))
                .ToArray(),
            new[] { Enumerable.Range(0, 23).ToArray(), new[] { 0, 23 } }
        );
        foreach (int count in new[] { 20, 21 })
        {
            var c = new GraphCursor(longFork, 0, () => 0);
            for (int step = 0; step <= count; step++)
                c.Observe(step * 100, 0, 0, 32, 32, 32);
            c.CheckTrial(0, count * 100, 0, 0, false);
            bool returning = c.CheckTrial(6, count * 100, 0, 0, false);
            check(
                count == 20
                    ? returning && c.TrialFork == 0 && c.TargetIndex == 20
                    : !returning && c.TrialFork < 0 && c.TargetIndex == 22,
                $"TRY memory boundary after {count} completed waypoints"
            );
        }
        var otherBot = new GraphCursor(forkGraph, 0, () => 0);
        otherBot.Observe(0, 0, 0, 32, 32, 32);
        check(otherBot.TargetIndex == 1, "untried exits are per bot");
        for (int failure = 0; failure < 2; failure++)
        {
            otherBot.CheckTrial(failure * 10, 40, 0, 0, false);
            otherBot.CheckTrial(failure * 10 + 6, 40, 0, 0, false);
            otherBot.Observe(0, 0, 0, 32, 32, 32);
        }
        check(
            otherBot.TargetIndex == 1,
            "all exits blocked retries weighted exits after exhausting alternatives"
        );
        check(
            WaypointCycle.Next(WaypointAction.Ladder) == WaypointAction.Jump,
            "re-click can replace a ladder movement type with jump"
        );
        check(
            RouteJump.CanReach(20, 0, 2, true)
                && !RouteJump.CanReach(40, 0, 0, true)
                && !RouteJump.CanReach(0, 0, 30, true)
                && !RouteJump.CanReach(0, 0, 0, false),
            "jump takeoff requires close grounded contact"
        );
        check(
            WaypointCycle.Next(WaypointAction.Crouch) == WaypointAction.Lock
                && WaypointCycle.Next(WaypointAction.Lock) == WaypointAction.Try
                && WaypointCycle.Next(WaypointAction.Try) == WaypointAction.Branch,
            "crouch point cycles to the branch action"
        );
        check(
            WaypointCycle.Next(WaypointAction.Attack) == WaypointAction.Slow,
            "re-click can advance from attack to slow"
        );
        var slowGraph = new RouteGraph(
            new[] { new GraphPoint(0, 0, 0), new GraphPoint(100, 0, 0, "slow"), new GraphPoint(200, 0, 0) },
            new[] { new[] { 0, 1, 2 } }
        );
        check(
            !RouteSlow.Required(slowGraph, 0, 1, false, 49, 0, 0)
                && RouteSlow.Required(slowGraph, 0, 1, false, 50, 0, 0),
            "slow zone begins at incoming midpoint"
        );
        check(
            RouteSlow.Required(slowGraph, 1, 2, false, 150, 0, 0)
                && !RouteSlow.Required(slowGraph, 1, 2, false, 151, 0, 0),
            "slow zone ends at outgoing midpoint"
        );
        check(
            RouteSlow.Required(slowGraph, 0, 1, false, 90, 0, 0)
                && RouteSlow.Required(slowGraph, 1, 2, false, 90, 0, 0),
            "early waypoint arrival keeps slow input continuous"
        );
        check(!RouteSlow.Required(slowGraph, 1, 2, true, 100, 0, 0), "completed route releases slow input");
        check(
            RouteSlow.Required(slowGraph, -1, 1, false, 80, 0, 0)
                && !RouteSlow.Required(slowGraph, -1, 1, false, 20, 0, 0),
            "spawn selects incoming slow leg without cursor history"
        );
        var slope = new RouteGraph(
            new[] { new GraphPoint(0, 0, 0), new GraphPoint(0, 0, 100, "slow"), new GraphPoint(100, 0, 100) },
            new[] { new[] { 0, 1, 2 } }
        );
        check(
            !RouteSlow.Required(slope, 0, 1, false, 0, 0, 49)
                && RouteSlow.Required(slope, 0, 1, false, 0, 0, 51),
            "slow midpoint supports vertical and sloping segments"
        );
        var split = new RouteGraph(
            new[] { new GraphPoint(0, 0, 0, "slow"), new GraphPoint(100, 0, 0), new GraphPoint(0, 200, 0) },
            new[] { new[] { 0, 1 }, new[] { 0, 2 } }
        );
        check(
            RouteSlow.Required(split, 0, 2, false, 0, 90, 0)
                && !RouteSlow.Required(split, 0, 2, false, 0, 110, 0),
            "junction slow zone follows chosen outgoing branch"
        );
        check(RouteSlow.Marker(0, 0, 0, 0).Length == 2, "slow marker uses two short bars");
        check(
            AttackSpacing.Blocks(60, 0, 35, 10, 0)
                && !AttackSpacing.Blocks(60, 0, -10, 0, 0)
                && !AttackSpacing.Blocks(60, 0, 35, 40, 0)
                && !AttackSpacing.Blocks(60, 0, 70, 0, 0)
                && !AttackSpacing.Blocks(60, 0, 30, 0, 80),
            "knife lane distinguishes blockers from adjacent teammates"
        );
        check(
            RouteInsertion.ShouldMerge(0, 1, false, false, 2)
                && !RouteInsertion.ShouldMerge(0, 0, false, false, 2)
                && !RouteInsertion.ShouldMerge(0, 1, true, false, 2)
                && !RouteInsertion.ShouldMerge(0, 1, false, true, 2),
            "quick merge only while appending to another route"
        );
        check(
            RouteInsertion.CanCancel(3000, 3, 3, "a", "a")
                && !RouteInsertion.CanCancel(3001, 3, 3, "a", "a")
                && !RouteInsertion.CanCancel(1, 2, 3, "a", "a")
                && !RouteInsertion.CanCancel(1, 3, 3, "changed", "a"),
            "quick merge cancellation respects time, point and concurrent edits"
        );
        int[][] pathsForPick = { new[] { 0, 1, 2 }, new[] { 3, 1, 4 } };
        check(
            RouteInsertion.PickAnchor(pathsForPick, 1, 1) == (1, 1),
            "quick point keeps active junction route"
        );
        check(RouteInsertion.PickAnchor(pathsForPick, 0, 3) == (1, 0), "quick point switches routes");
        check(
            RouteInsertion.PickAnchor(pathsForPick, 0, 2) == (0, 2)
                && RouteInsertion.PickAnchor(pathsForPick, 1, 7) == (-1, -1),
            "quick point endpoint and missing point"
        );
        check(
            RouteInsertion.BeyondEnd(
                new GraphPoint(2106, -3128, 2132),
                new GraphPoint(2061, -3458, 2162),
                1996,
                -3539,
                2167
            ),
            "quick extension after Moria 308 keeps 317 last"
        );
        var lower = new GraphPoint(1828, -3364, 1995);
        var top = new GraphPoint(1844, -3360, 2085);
        check(
            RouteInsertion.BeyondEnd(lower, top, 1877, -3379, 2158),
            "quick ladder extension keeps old endpoint first"
        );
        check(
            !RouteInsertion.BeyondEnd(lower, top, 1832, -3362, 2030)
                && !RouteInsertion.BeyondEnd(lower, top, 2020, -3360, 2158),
            "quick ladder preserves interior and off-axis insertion"
        );
        int[][] successors = { new[] { 1 }, new[] { 2, 3 }, new[] { 4 }, new[] { 4 }, Array.Empty<int>() };
        check(
            RouteInsertion.WouldLoop(successors, 4, 0)
                && RouteInsertion.WouldLoop(successors, 1, 1)
                && !RouteInsertion.WouldLoop(successors, 2, 3),
            "quick link refuses upstream cycles across junctions"
        );
        var sharedEnd = new List<int>[]
        {
            new() { 97, 308 },
            new() { 183, 308 },
        };
        check(
            !RouteInsertion.ClosedWithExit(true, 308, sharedEnd),
            "shared terminal 309 allows append despite old merge flag"
        );
        sharedEnd[1].Add(309);
        check(
            RouteInsertion.ClosedWithExit(true, 308, sharedEnd)
                && !RouteInsertion.ClosedWithExit(true, 309, sharedEnd),
            "shared terminal with a real continuation remains protected"
        );
        foreach (
            var t in new[] { (0f, 0f, 0f), (5000f, -7120f, 90f), (-800f, 403f, 180f), (2301f, 2301f, -90f) }
        )
        {
            float angle = t.Item3 * MathF.PI / 180,
                fx = MathF.Cos(angle),
                fy = MathF.Sin(angle);
            var rungBase = new GraphPoint(t.Item1, t.Item2, 100, "ladder", t.Item3);
            var rungEnd = new GraphPoint(rungBase.X + fx * 26, rungBase.Y + fy * 26, 245, "ladder", t.Item3);
            check(
                BotNav.RouteTerrain.Inclined(rungBase, rungEnd)
                    && !BotNav.RouteTerrain.Inclined(rungEnd, rungBase),
                "inclined climb uses local heading"
            );
            check(
                !BotNav.RouteTerrain.Inclined(rungBase, rungEnd with { X = rungBase.X, Y = rungBase.Y }),
                "vertical ladder keeps normal guidance"
            );
            check(
                BotNav.RouteTerrain.Inclined(
                    rungBase,
                    rungEnd with
                    {
                        X = rungBase.X + 5 * fx,
                        Y = rungBase.Y + 5 * fy,
                    }
                ),
                "shallow ladder face uses straight approach"
            );
            var stride = BotNav.RouteTerrain.Ahead(
                rungBase.X,
                rungBase.Y,
                rungBase.X + fx * 500,
                rungBase.Y + fy * 500,
                144
            );
            check(
                Math.Abs(stride.X - rungBase.X - fx * 144) < .01
                    && Math.Abs(stride.Y - rungBase.Y - fy * 144) < .01,
                "stride follows rotated approach"
            );
            var offset = BotNav.RouteTerrain.Ahead(
                rungBase.X,
                rungBase.Y,
                rungBase.X + fx * 100,
                rungBase.Y + fy * 100,
                40,
                56
            );
            check(
                Math.Abs((offset.Y - rungBase.Y) * fx - (offset.X - rungBase.X) * fy - 56) < .01,
                "bypass side rotates with direction"
            );
        }
        check(
            BotNav.RouteTerrain.Narrow(true, false, true)
                && !BotNav.RouteTerrain.Narrow(false, false, false)
                && !BotNav.RouteTerrain.Narrow(true, true, true),
            "ledge requires center support and missing side"
        );
        check(
            BotNav.RouteTerrain.SafeFraction(2, 6) == 0 && BotNav.RouteTerrain.SafeFraction(6, 6) == .5f,
            "stop short of missing span"
        );
        check(
            BotNav.RouteTerrain.LowObstacle(true, false, true)
                && !BotNav.RouteTerrain.LowObstacle(true, true, true)
                && !BotNav.RouteTerrain.LowObstacle(true, false, false),
            "jump requires headroom and supported landing"
        );
        var stairsGraph = new RouteGraph(
            new[] { new GraphPoint(9999, -10517, 1602, "lock"), new GraphPoint(10628, -10818, 594) },
            new[] { new[] { 0, 1 } }
        );
        check(
            BotNav.TraversalRecovery.NearbyAfterJump(stairsGraph, 9759, -10526, 1600) == 0,
            "stair reset reacquires LOCK after fall teleport"
        );
        var locked = new GraphCursor(
            new RouteGraph(
                new[]
                {
                    new GraphPoint(0, 0, 0, "lock"),
                    new GraphPoint(200, 0, 0),
                    new GraphPoint(400, 0, 0),
                },
                new[] { new[] { 0, 1, 2 } }
            ),
            0
        );
        check(
            locked.RouteLocked
                && Nvm.ZRTools.RouteBeamText.Lines(RouteWait.Label("lock"), 0, 0, 0, 0).Length == 16,
            "LOCK on approach and visible label"
        );
        locked.Observe(0, 0, 0, 32, 32, 32, false);
        check(locked.RouteLocked && locked.TargetIndex == 1, "LOCK through exit");
        locked.Observe(200, 0, 0, 32, 32, 32, false);
        check(!locked.RouteLocked && locked.TargetIndex == 2, "LOCK releases beyond exit");
        var ride = new GraphCursor(
            new RouteGraph(
                new[] { new GraphPoint(0, 0, 0, "ride"), new GraphPoint(100, 0, 0) },
                new[] { new[] { 0, 1 } }
            ),
            0
        );
        check(
            RouteWait.Platform("func_tracktrain")
                && !RouteWait.Platform("worldspawn")
                && !RouteWait.Platform("player"),
            "ride requires platform support"
        );
        ride.CompleteWaitPoint();
        check(
            ride.TargetIndex == 1
                && Nvm.ZRTools.RouteBeamText.Lines(RouteWait.Label("ride"), 0, 0, 0, 0).Length == 18,
            "ride renders and selects exit"
        );
        var stack = new GraphPoint(0, 0, 0, "stack");
        var windows = new StackWindows();
        check(
            windows.Join(stack, 0, 2) == 22
                && windows.Join(stack, 0, 21) == 22
                && windows.Join(stack, 1, 7) == 27,
            "STACK shares one deadline only at the same point"
        );
        check(windows.Join(stack, 0, 22) == 42, "STACK starts a new window after release");
        windows.Clear();
        check(windows.Join(stack, 0, 23) == 43, "round clears stack windows");
        var sc = new GraphCursor(
            new RouteGraph(new[] { stack, new GraphPoint(100, 0, 0) }, new[] { new[] { 0, 1 } }),
            0,
            () => 0
        );
        check(
            sc.Observe(0, 0, 0, 128, 64, 128) == null && sc.TargetIndex == 0,
            "STACK cannot be consumed as ordinary walk"
        );
        sc.CompleteWaitPoint();
        check(
            sc.TargetIndex == 1
                && Nvm.ZRTools.RouteBeamText.Lines(RouteWait.Label("stack"), 0, 0, 0, 0).Length == 16,
            "STACK resumes normally and renders"
        );
        var waitGraph = new RouteGraph(
            new[] { new GraphPoint(0, 0, 0, "wait"), new GraphPoint(0, 0, 600), new GraphPoint(100, 0, 600) },
            new[] { new[] { 0, 1, 2 } }
        );
        var waitCursor = new GraphCursor(waitGraph, 0, () => 0);
        check(
            waitCursor.Observe(0, 0, 0, 128, 64, 128) == null && waitCursor.TargetIndex == 0,
            "ordinary graph arrival cannot consume a wait point"
        );
        waitCursor.CompleteWaitPoint();
        check(
            waitCursor.LastReached == 0 && waitCursor.TargetIndex == 1,
            "wait selects its outgoing edge once"
        );
        check(
            RouteWait.Arrived(waitGraph.Points[0], 23, 0, 0, true)
                && !RouteWait.Arrived(waitGraph.Points[0], 25, 0, 0, true)
                && !RouteWait.Arrived(waitGraph.Points[0], 0, 0, 0, false),
            "wait requires precise grounded boarding"
        );
        check(
            !RouteWait.ExitNearby(waitGraph.Points[1], 0, 0, 0)
                && RouteWait.ExitNearby(waitGraph.Points[1], 0, 0, 590),
            "elevator wait releases near destination height rather than original boarding height"
        );
        check(
            !RouteWait.ExitNearby(new GraphPoint(1000, 0, 0), 0, 0, 0),
            "long horizontal wait connection cannot release early"
        );
        check(
            !RouteWait.Release(true, false, true)
                && !RouteWait.Release(true, true, false)
                && !RouteWait.Release(false, true, true)
                && RouteWait.Release(true, true, true),
            "wait exit requires proximity corridor and floor support"
        );
        check(
            RouteWait.Label("wait") == "WAIT"
                && RouteWait.Label("crouch") == "CROUTCH"
                && RouteWait.Label("walk") == "",
            "wait and crouch labels use requested text"
        );
        int waitRolls = 0;
        var waitSplit = new RouteGraph(
            new[] { new GraphPoint(0, 0, 0, "wait"), new GraphPoint(100, 0, 0), new GraphPoint(0, 100, 0) },
            new[] { new[] { 0, 1 }, new[] { 0, 2 } }
        );
        var splitWait = new GraphCursor(waitSplit, 0, () =>
        {
            waitRolls++;
            return .9;
        });
        splitWait.CompleteWaitPoint();
        check(
            splitWait.TargetIndex == 2 && waitRolls == 1,
            "wait junction selects one branch and does not reroll while held"
        );
        var beamWait = Nvm.ZRTools.RouteBeamText.Lines("WAIT", 0, 0, 0, 0);
        var beamCrouch = Nvm.ZRTools.RouteBeamText.Lines("CROUTCH", 0, 0, 0, 0);
        check(
            beamWait.Length == 12 && beamCrouch.Length == 30,
            "WAIT and CROUTCH use compact beam lettering"
        );
        check(Nvm.ZRTools.RouteBeamText.Lines("U", 0, 0, 0, 0).Length == 6, "U uses six lines");
        check(
            beamWait.All(l => l.X1 == 0 && l.X2 == 0)
                && beamWait.Min(l => Math.Min(l.Z1, l.Z2)) == 12
                && beamWait.Max(l => Math.Max(l.Z1, l.Z2)) == 33,
            "beam text is upright with a twenty-one-unit letter height after a thirty percent size reduction"
        );
        var turned = Nvm.ZRTools.RouteBeamText.Lines("WAIT", 0, 0, 0, 90);
        check(
            Math.Abs(turned[0].X1 + beamWait[0].Y1) < .001f
                && Math.Abs(turned[0].Y1 - beamWait[0].X1) < .001f,
            "beam lettering rotates with the saved placement yaw"
        );
        check(
            Nvm.ZRTools.RouteBeamText.Lines("SLOW", 0, 0, 0, 0).Length == 19
                && RouteWait.Label("slow") == "SLOW",
            "SLOW uses the same blue beam alphabet"
        );
        var selectedLetterEdges = new[] { new RouteMarkerEdge(2, 3) };
        check(
            RouteMarkerSelection.PointSelected(selectedLetterEdges, 2)
                && RouteMarkerSelection.PointSelected(selectedLetterEdges, 3)
                && !RouteMarkerSelection.PointSelected(selectedLetterEdges, 4),
            "lettering highlights selected route start and end points only"
        );
        var chain = new RouteGraph(
            new[]
            {
                new GraphPoint(0, 0, 500, "ladder", -90),
                new GraphPoint(0, 0, 600),
                new GraphPoint(0, -20, 760, "ladder", -90),
            },
            new[] { new[] { 0, 1, 2 } }
        );
        var transfer = new GraphCursor(chain, 1);
        check(
            !transfer.FollowConnectedClimb(90, -20, 640)
                && !transfer.FollowConnectedClimb(0, -20, 600)
                && transfer.FollowConnectedClimb(0, -20, 640)
                && transfer.TargetIndex == 2,
            "attached transfer requires height and the connected ladder corridor"
        );
        check(
            transfer.LowerClimb(0, 0, 490) == 0 && transfer.LowerClimb(100, 0, 490) == -1,
            "fall recovery stays on nearby earlier climbs"
        );
        var direct = new BotNav.DirectApproachWatch();
        check(
            !direct.Observe(0, 1, 0, 0, 0) && !direct.Observe(1.9f, 1, 0, 0, 0),
            "direct fallback waits before overriding native navigation"
        );
        check(
            direct.Observe(2, 1, 10, 0, 0),
            "two seconds in the same small area enables checked direct fallback"
        );
        check(
            !direct.Observe(3, 1, 30, 0, 0) && !direct.Observe(4.9f, 1, 30, 0, 0),
            "leaving the area resets the direct fallback delay"
        );
        check(!direct.Observe(5, 2, 30, 0, 0), "new route target gets a fresh native navigation attempt");
        var liftGraph = new RouteGraph(
            new[] { new GraphPoint(0, 0, 339), new GraphPoint(10, 25, 852), new GraphPoint(0, 160, 852) },
            new[] { new[] { 0, 1, 2 } }
        );
        var liftCursor = new GraphCursor(liftGraph, 0);
        check(
            liftCursor.IsVerticalBoarding(0) && !liftCursor.IsVerticalBoarding(1),
            "captured elevator point pair identifies the boarding waypoint"
        );
        check(
            liftCursor.Observe(100, 0, 337, 128, 64, 128) == null && liftCursor.TargetIndex == 0,
            "elevator boarding cannot be consumed while bot is still outside the car"
        );
        check(
            liftCursor.Observe(10, 0, 337, 128, 64, 128)?.Point == 0 && liftCursor.TargetIndex == 1,
            "physically entering elevator accepts boarding point"
        );
        var dir = RouteJump.Direction(0, -100);
        check(
            dir is { } d && d.X == 0 && d.Y == -1 && RouteJump.Direction(0, 0) == null,
            "jump follows outgoing edge direction"
        );
        check(
            RouteJump.HoldForward(1, 2, 3, false)
                && RouteJump.HoldForward(2.5f, 2, 3, true)
                && !RouteJump.HoldForward(2.5f, 2, 3, false)
                && !RouteJump.HoldForward(3, 2, 3, true),
            "forward held throughout flight with hard timeout"
        );
        var jumpGraph = new RouteGraph(
            new[] { new GraphPoint(0, 0, 0, "jump"), new GraphPoint(150, 0, 0) },
            new[] { new[] { 0, 1 } }
        );
        var cursor = new GraphCursor(jumpGraph, 0);
        check(
            cursor.Observe(70, 0, 0, 128, 64, 128) == null && cursor.Stage == 0,
            "jump takeoff cannot be skipped by overlapping next point radius"
        );
        check(
            cursor.Observe(20, 0, 0, 128, 64, 128)?.Point == 0 && cursor.Stage == 1,
            "jump takeoff advances along selected edge at close range"
        );
        check(
            RouteWait.Label("jump") == "JUMP"
                && Nvm.ZRTools.RouteBeamText.Lines("JUMP", 0, 0, 0, 0).Length == 19,
            "JUMP beam lettering"
        );
        check(
            WaypointCycle.StartsBranch(WaypointCycle.Next(WaypointAction.Lock))
                && WaypointCycle.StartsBranch(WaypointAction.Branch)
                && !WaypointCycle.StartsBranch(WaypointAction.NewRoute)
                && !WaypointCycle.StartsBranch(WaypointAction.Walk),
            "TRY and BRANCH arm a new leg without detaching the anchor"
        );
        var splitTest = new RouteGraph(
            new[]
            {
                new GraphPoint(0, 0, 0),
                new GraphPoint(100, 0, 0, "try"),
                new GraphPoint(200, 0, 0),
                new GraphPoint(100, 100, 0),
            },
            new[] { new[] { 0, 1, 2 }, new[] { 1, 3 } }
        );
        check(
            splitTest.Next[1].SequenceEqual(new[] { 2, 3 })
                && splitTest.Previous[3].SequenceEqual(new[] { 1 })
                && splitTest.Percent[1].All(w => w == 50),
            "TRY placement preserves original continuation and adds an equal exit"
        );
        check(
            WaypointCycle.Next(WaypointAction.Lock) == WaypointAction.Try
                && WaypointCycle.Next(WaypointAction.Try) == WaypointAction.Branch
                && WaypointCycle.Next(WaypointAction.Branch) == WaypointAction.NewRoute
                && WaypointCycle.Next(WaypointAction.NewRoute) == WaypointAction.Walk,
            "editor actions cycle back to walk"
        );
        check(
            Nvm.ZRTools.RouteBeamText.Lines(
                WaypointCycle.ActionLabel(WaypointAction.Branch),
                0,
                0,
                0,
                0
            ).Length > 20,
            "branch lettering"
        );
        check(
            WaypointCycle.ActionLabel(WaypointAction.NewRoute) == ""
                && Nvm.ZRTools.RouteArrow.Lines(0, 0, 0, null, null, 0).Length == 2,
            "detached point uses standard endpoint X without lettering"
        );
        var bypass = RouteDetach.Without(new[] { 265, 279, 266 }, 279);
        check(
            bypass.SequenceEqual(new[] { 265, 266 }) && RouteDetach.RestoreIndex(bypass, 265, 266) == 1,
            "Pirates #280 detaches from #266 -> #267 and restores at the same gap"
        );
        check(
            RouteDetach.RestoreIndex(new[] { 265, 301, 266 }, 265, 266) == -1,
            "never overwrite a later edit to the detached gap"
        );
        check(
            RouteDetach.RestoreIndex(new[] { 4, 5 }, null, 4) == 0
                && RouteDetach.RestoreIndex(new[] { 4, 5 }, 5, null) == 2,
            "restore first and last points"
        );
        check(
            RouteDetach.Without(new[] { 279 }, 279).Length == 0
                && RouteDetach.RestoreIndex(Array.Empty<int>(), null, null) == 0,
            "singleton detach and restore"
        );
        check(
            RouteDetach.RestoreIndex(new[] { 1, 2, 1, 2 }, 1, 2) == -1,
            "ambiguous restoration is rejected"
        );
        check(
            !RouteJump.UseCrouch(false, 0)
                && RouteJump.UseCrouch(false, 1)
                && !RouteJump.UseCrouch(false, 2)
                && RouteJump.UseCrouch(true, 2),
            "recovery alternates crouch by cycle even after side movement resets attempt count"
        );
        check(
            !BotNav.SwimmingSteering.Active(.1f, 1, false, true)
                && BotNav.SwimmingSteering.Active(.8f, 2, false, true),
            "swimming steering ignores shallow water and activates at swim depth"
        );
        check(
            !BotNav.SwimmingSteering.Active(1, 3, true, true)
                && !BotNav.SwimmingSteering.Active(1, 3, false, false),
            "swim inputs cannot override freeze or ladder movement"
        );
        check(
            BotNav.SwimmingSteering.Calculate(200, 0, -20, true).Up == -1,
            "follow submerged downhill segments"
        );
        check(
            BotNav.SwimmingSteering.Calculate(200, 0, -20, true, true).Up == 0,
            "release duck to run on bottom"
        );
        check(
            BotNav.SwimmingSteering.Calculate(200, 0, -20).Up == 0
                && BotNav.SwimmingSteering.Calculate(200, 0, 40, true).Up == 1,
            "do not dive on a level path or exit"
        );
        check(
            BotNav.SwimmingSteering.LowerLane(500, 350, 125, -220)
                && !BotNav.SwimmingSteering.LowerLane(150, 350, 125, -220),
            "water rejoin only when far below original goal"
        );
        check(
            !BotNav.SwimmingSteering.LowerLane(500, 490, 250, -120)
                && !BotNav.SwimmingSteering.LowerLane(500, 300, 0, 180),
            "swim rejoin excludes distant and overhead starts"
        );
        var swim = BotNav.SwimmingSteering.Calculate(300, 400, 70);
        check(
            MathF.Abs(swim.X - .6f) < .001f && MathF.Abs(swim.Y - .8f) < .001f && swim.Up == 1,
            "swim steers forward and ascends toward a higher waypoint"
        );
        check(
            BotNav.SwimmingSteering.Calculate(0, 0, -80).Up == -1
                && BotNav.SwimmingSteering.Calculate(100, 0, 20).Up == 0,
            "swim supports deeper points without forcing upward motion on level routes"
        );
        check(
            BotNav.SwimmingSteering.Calculate(0, 0, 0) == new BotNav.SwimDirection(0, 0, 0),
            "swim waypoint coincidence produces no invalid direction"
        );
        check(
            !RouteJump.RaisedCrouch(18) && RouteJump.RaisedCrouch(60) && !RouteJump.RaisedCrouch(100),
            "box jump requires a reachable raised crouch destination"
        );
        check(
            !RouteJump.DuckDuring(1.02f, 1, 2, RouteJump.BoxDuckDelay)
                && RouteJump.DuckDuring(1.04f, 1, 2, RouteJump.BoxDuckDelay),
            "planned box jump ducks shortly after takeoff instead of 120 ms late"
        );
        check(!RouteJump.DuckDuring(2, 1, 2, RouteJump.BoxDuckDelay), "jump duck releases at its deadline");
        check(
            RouteJump.FailedRaisedLanding(956, 896, true)
                && !RouteJump.FailedRaisedLanding(956, 950, true)
                && !RouteJump.FailedRaisedLanding(956, 896, false),
            "failed box jump retries only once grounded below the landing"
        );
        var retryGraph = new RouteGraph(
            new[]
            {
                new GraphPoint(0, 0, 0, "jump"),
                new GraphPoint(80, 0, 60, "crouch"),
                new GraphPoint(160, 0, 60),
            },
            new[] { new[] { 0, 1, 2 } }
        );
        var retryCursor = new GraphCursor(retryGraph, 0);
        retryCursor.Observe(0, 0, 0, 24, 24, 24);
        check(
            retryCursor.RecoverAt(0) && retryCursor.TargetIndex == 0,
            "failed box landing can recover its connected takeoff"
        );
        check(
            retryCursor.Observe(0, 0, 0, 24, 24, 24)?.Point == 0 && retryCursor.TargetIndex == 1,
            "replaying takeoff reconnects the original raised landing"
        );
        check(
            RouteJump.AtTakeoff(4, 3, 2) && !RouteJump.AtTakeoff(20, 0, 0) && !RouteJump.AtTakeoff(0, 0, 25),
            "launch at the marker without an extra run-up"
        );
        check(
            BotNav.BreakableObstacle.Eligible("func_breakable", 100, true)
                && BotNav.BreakableObstacle.Eligible("func_physbox", 999999, true)
                && BotNav.BreakableObstacle.Eligible("prop_physics_multiplayer", 50, true),
            "damageable brush and prop blockers receive attacks"
        );
        check(
            !BotNav.BreakableObstacle.Eligible("player", 100, true)
                && !BotNav.BreakableObstacle.Eligible("worldspawn", 100, true)
                && !BotNav.BreakableObstacle.Eligible("prop_door_rotating", 100, true),
            "players world and ordinary doors are not treated as breakables"
        );
        check(
            !BotNav.BreakableObstacle.Eligible("func_breakable", 0, true)
                && !BotNav.BreakableObstacle.Eligible("prop_dynamic", 100, false),
            "destroyed and invulnerable blockers stop forced attacks"
        );
        check(
            BotNav.BreakableObstacle.Fresh(1, .5f)
                && !BotNav.BreakableObstacle.Fresh(1, .3f)
                && !BotNav.BreakableObstacle.Fresh(float.NaN, 0),
            "attack input expires when obstacle checks stop"
        );
        check(
            BotNav.BreakableObstacle.Forward(80) && !BotNav.BreakableObstacle.Forward(20),
            "attack approaches knife range then stops pushing"
        );
        string root = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../examples/routes"));
        foreach (string path in Directory.GetFiles(root, "*.draft.json"))
        {
            using var json = JsonDocument.Parse(File.ReadAllText(path));
            string map = json.RootElement.GetProperty("map").GetString()!;
            var graph = RouteGraph.Parse(File.ReadAllText(path), map);
            var draft = SavedRouteDraft.Parse(File.ReadAllText(path), map);
            var reloaded = RouteGraph.Parse(JsonSerializer.Serialize(draft, SavedRouteDraft.Json), map);
            check(
                graph.Points.SequenceEqual(reloaded.Points) && graph.FinishIndex == reloaded.FinishIndex,
                "preserve saved movements, attacks and WIN on " + map
            );
            check(
                Enumerable
                    .Range(0, graph.Points.Length)
                    .All(i =>
                        graph.Next[i].SequenceEqual(reloaded.Next[i])
                        && graph.Percent[i].SequenceEqual(reloaded.Percent[i])
                    ),
                "preserve exits and branch percentages on " + map
            );
            check(
                graph.Points.All(p =>
                    WaypointCycle.FromMovement(p.Movement).ToString().ToLowerInvariant() == p.Movement
                ),
                "all saved movements have a cycle entry on " + map
            );
            check(
                graph.Points.Length > 0
                    && json.RootElement.GetProperty("routes")
                        .EnumerateArray()
                        .All(r => r.GetProperty("points").GetArrayLength() > 0),
                "published live route validates: " + map + " (" + graph.Points.Length + " points)"
            );
        }
    }
}
