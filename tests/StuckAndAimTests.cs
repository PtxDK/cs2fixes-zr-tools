using BotNav;
using Nvm.Routes;

public static class StuckAndAimTests
{
    public static void Run(Action<bool, string> check)
    {
        check(
            RouteAttack.AutoDetect("func_door", false)
                && RouteAttack.AutoDetect("func_door_rotating", false)
                && RouteAttack.AutoDetect("prop_door_rotating", false),
            "normal placer detects non-damageable useable doors including captured func_door"
        );
        check(
            RouteAttack.AutoDetect("func_button", false) && !RouteAttack.AutoDetect("worldent", false),
            "non-damageable buttons detected without converting static world surfaces"
        );
        var ledge = new ObstacleRetry();
        for (int tick = 0; tick <= 16; tick++)
        {
            int side = ledge.Observe(1, tick * .25f, 0, 0, 0, grounded: true, stepUp: true);
            check(
                (side != 0) == (tick is 4 or 16),
                "retry a stalled climb after one second, then respect cooldown"
            );
        }
        var retry = new ObstacleRetry();
        int Sample(int tick, int goal = 1, float x = 0, bool air = false) =>
            retry.Observe(goal, tick * .25f, x, 0, air ? 40 : 0, !air);
        for (int i = 0; i < 9; i++)
            check(Sample(i, air: i == 5) == 0, "wait for stalled landing");
        check(Sample(9) == -1 && Sample(10) == 0, "retry once after vertical-only movement");
        for (int i = 11; i < 25; i++)
            check(Sample(i) == 0, "suppress repeated retries");
        check(Sample(25) == 1, "alternate approach side");
        for (int i = 27; i < 50; i++)
            check(Sample(i, x: i * 10) == 0, "forward motion needs no retry");
        check(Sample(80, 2) == 0, "new segment resets stalled position");
        var suspended = new ObstacleRetry();
        for (int i = 0; i <= 16; i++)
            check(
                (suspended.Observe(1, i * .25f, 0, 0, 6 * (i % 2), false) != 0) == (i == 16),
                "suspended bot must have four seconds without horizontal or vertical progress"
            );
        var bouncing = new ObstacleRetry();
        var falling = new ObstacleRetry();
        for (int i = 0; i < 20; i++)
        {
            check(
                falling.Observe(1, i * .25f, 0, 0, 600 - i * 30, false) == 0,
                "a single long fall never starts a retreat"
            );
            int action = bouncing.Observe(1, i * .25f, 0, 0, i % 3 == 0 ? 0 : 30, false);
            check((action != 0) == (i == 9), "vertical oscillation can escape without a sampled landing");
        }
        var doorGraph = new RouteGraph(
            new[]
            {
                new GraphPoint(7.823f, -1672.071f, 344.031f),
                new GraphPoint(-1.446f, -1552.998f, 346.031f),
                new GraphPoint(-404.726f, -1528.341f, 346.031f),
            },
            new[] { new[] { 0, 1, 2 } }
        );
        check(doorGraph.TightCorners[1], "captured stair-door turn requires close arrival");
        var doorCursor = new GraphCursor(doorGraph, 1);
        check(
            doorCursor.Observe(-7.66f, -1679.15f, 346, 128, 64, 128) == null && doorCursor.TargetIndex == 1,
            "stair landing cannot consume doorway turn 126 units early"
        );
        check(
            doorCursor.Observe(-1.446f, -1552.998f, 346, 128, 64, 128)?.Point == 1
                && doorCursor.TargetIndex == 2,
            "reaching doorway permits the left turn afterward"
        );
        var straight = new RouteGraph(
            new[] { new GraphPoint(0, 0, 0), new GraphPoint(100, 0, 0), new GraphPoint(200, 0, 0) },
            new[] { new[] { 0, 1, 2 } }
        );
        check(!straight.TightCorners.Any(x => x), "straight route retains normal waypoint tolerance");
        check(
            !RouteAttack.AutoDetectSurface("func_door", false, 1)
                && !RouteAttack.AutoDetectSurface("func_physbox", true, .96f)
                && RouteAttack.AutoDetectSurface("func_door", false, 0),
            "elevator floors remain normal points while vertical door faces auto-detect interactions"
        );
        var downGraph = new RouteGraph(
            new[]
            {
                new GraphPoint(285, -6077, 850),
                new GraphPoint(285, -6041, 772, "ladder", -90),
                new GraphPoint(246, -6009, 706),
            },
            new[] { new[] { 0, 1, 2 } }
        );
        check(downGraph.DescendingLadders[1], "captured first Raccoon ladder is a descent");
        static bool Descends(float upper) =>
            new RouteGraph(
                new[]
                {
                    new GraphPoint(0, 0, 100),
                    new GraphPoint(0, 40, 70, "ladder", 90),
                    new GraphPoint(0, 60, upper, "ladder", 90),
                },
                new[] { new[] { 0, 1, 2 } }
            ).DescendingLadders[1];
        check(
            !Descends(180) && Descends(85),
            "follow the next rung above the entry floor, preserving actual drops"
        );
        var descent = new GraphCursor(downGraph, 1);
        check(
            descent.Observe(285, -6041, 848, 128, 64, 128, true) == null,
            "descending rung is not accepted while bot remains at upper floor"
        );
        check(
            descent.Observe(285, -6041, 760, 128, 64, 128, true)?.Point == 1 && descent.TargetIndex == 2,
            "descending past rung selects lower landing"
        );
        var fallen = new GraphCursor(downGraph, 1);
        check(
            fallen.Observe(285, -6041, 706, 128, 64, 128, false)?.Point == 1,
            "already landed below descending rung is not sent upward again"
        );
        var upGraph = new RouteGraph(
            new[]
            {
                new GraphPoint(-108, -6950, 712),
                new GraphPoint(-108, -7008, 760, "ladder", -90),
                new GraphPoint(-92, -7010, 826, "crouch"),
            },
            new[] { new[] { 0, 1, 2 } }
        );
        check(!upGraph.DescendingLadders[1], "pipe-entry ladder remains ascending");
        var gate = new AttackCycle();
        gate.Update(0, true, true, 100, false, false, true);
        check(gate.TryUse(), "closed door receives initial Use tap");
        for (int i = 1; i <= 10; i++)
            gate.Update(i * .5f, true, true, 100 + i, false, false, true);
        check(
            gate.Phase == AttackPhase.WaitInteraction && !gate.TryUse(),
            "closed timed door waits after ten swings without a second Use toggle"
        );
        gate.Update(30, true, true, 110, false, false, true);
        check(
            gate.Phase == AttackPhase.WaitInteraction,
            "twenty-five-second gate delay does not send bot backward"
        );
        gate.Update(31, true, false, 110, false, false, false);
        check(gate.Phase == AttackPhase.Probe, "opened door resumes forward attempt");
        gate.Update(32, true, false, 110, true, false, false);
        check(gate.Phase == AttackPhase.Complete, "forward passage completes after gate opens");
        var observation = new JumpObservation(0);
        check(
            observation.Sample(.1f, true) == null,
            "jump capture does not finish before actual airborne movement"
        );
        observation.Sample(.15f, false);
        observation.Sample(.8f, true);
        check(
            observation.Sample(.9f, true) == null && observation.Sample(1.05f, true) == "landed",
            "jump capture waits for stable landing"
        );
        var bounceCapture = new JumpObservation(0);
        bounceCapture.Sample(.1f, false);
        bounceCapture.Sample(.5f, true);
        bounceCapture.Sample(.6f, false);
        check(
            bounceCapture.LandedAt < 0 && bounceCapture.Sample(.7f, true) == null,
            "brief ground contact does not misclassify bouncing landing"
        );
        var fallCapture = new JumpObservation(0);
        check(
            fallCapture.Sample(6.1f, false) == "timeout",
            "long fall cannot keep demonstration capture open forever"
        );
        AppDomain.CurrentDomain.SetData("Nvm.ZRTools.Trial", true);
        try
        {
            check(
                StuckBotWatch.ReportOnly(false, false, false),
                "menu test suppresses kills before CT assignment"
            );
        }
        finally
        {
            AppDomain.CurrentDomain.SetData("Nvm.ZRTools.Trial", null);
        }
        check(!StuckBotWatch.ReportOnly(false, false, false), "ordinary recovery resumes after test");
        check(
            StuckBotWatch.ReportOnly(true, false, false)
                && StuckBotWatch.ReportOnly(false, true, false)
                && StuckBotWatch.ReportOnly(false, false, true),
            "solo, comparison and protected CT tests never request stuck kills"
        );
        var stuck = new StuckBotWatch();
        check(
            !stuck.Observe(0, true, false, false, 0, 0, 0)
                && !stuck.Observe(19.9f, true, false, false, 0, 0, 0)
                && stuck.Observe(20, true, false, false, 0, 0, 0),
            "stationary zombie times out at twenty seconds, not before"
        );
        var wall = new StuckBotWatch();
        wall.Observe(0, true, false, false, 0, 0, 0);
        check(
            wall.Observe(20, true, false, false, 3, 2, 0),
            "small jitter while running into a wall does not reset timeout"
        );
        var move = new StuckBotWatch();
        move.Observe(0, true, false, false, 0, 0, 0);
        move.Observe(15, true, false, false, 30, 0, 0);
        check(
            !move.Observe(20, true, false, false, 30, 0, 0) && move.Observe(35, true, false, false, 30, 0, 0),
            "meaningful displacement gives a fresh twenty seconds"
        );
        var attack = new StuckBotWatch();
        bool killed = false;
        for (int t = 0; t <= 60; t++)
            killed |= attack.Observe(t, true, t % 2 == 0, false, 0, 0, 0);
        check(!killed, "productive periodic attacks protect a stationary bot for a full minute");
        var queue = new StuckBotWatch();
        for (int t = 0; t <= 60; t++)
            killed |= queue.Observe(t, true, false, true, 0, 0, 0);
        check(!killed, "intentional attack queue never times out");
        queue.Observe(61, true, false, false, 0, 0, 0);
        check(
            !queue.Observe(80, true, false, false, 0, 0, 0) && queue.Observe(81, true, false, false, 0, 0, 0),
            "leaving queue starts a new twenty-second timeout"
        );
        var inactive = new StuckBotWatch();
        inactive.Observe(0, true, false, false, 0, 0, 0);
        inactive.Observe(19, false, false, false, 0, 0, 0);
        inactive.Observe(20, true, false, false, 0, 0, 0);
        check(
            !inactive.Observe(21, true, false, false, 0, 0, 0),
            "death, team or round ineligibility discards the old timer"
        );
        var bounce = new StuckBotWatch();
        bounce.Observe(0, true, false, false, 0, 0, 0);
        bool bounceKilled = false;
        for (int tick = 1; tick <= 40; tick++)
        {
            bool air = tick % 4 != 0;
            bounceKilled |= bounce.Observe(tick * .5f, true, false, false, 0, 0, air ? 55 : 0, !air);
        }
        check(
            bounceKilled,
            "jumping vertically against the same door cannot reset the twenty-second stuck timer"
        );
        var ladder = new StuckBotWatch();
        ladder.Observe(0, true, false, false, 0, 0, 0);
        ladder.Observe(15, true, false, false, 0, 0, 30);
        check(
            !ladder.Observe(21, true, false, false, 0, 0, 30),
            "vertical ladder or elevator progress counts as real movement"
        );
        var eye = new PlacementPoint(0, 0, 100);
        var dir = new PlacementPoint(1, 0, 0);
        check(
            RoutePointAim.Pick(eye, dir, new[] { new PlacementPoint(100, 0, 100) }, 8192) == 0,
            "floating elevator marker is selectable without any floor hit"
        );
        check(
            RoutePointAim.Pick(eye, dir, new[] { new PlacementPoint(100, 0, 100) }, 50) == -1,
            "marker behind a blocking wall is excluded by trace distance"
        );
        check(
            RoutePointAim.Pick(eye, dir, new[] { new PlacementPoint(-100, 0, 100) }, 8192) == -1,
            "marker behind camera cannot be selected"
        );
        check(
            RoutePointAim.Pick(
                eye,
                dir,
                new[] { new PlacementPoint(100, 20, 100), new PlacementPoint(200, 2, 100) },
                8192
            ) == 1,
            "crosshair alignment selects the intended floating marker"
        );
        check(
            RoutePointAim.Pick(
                eye,
                dir,
                new[] { new PlacementPoint(100, 0, 100), new PlacementPoint(200, 0, 100) },
                8192
            ) == 0,
            "overlapping markers select nearest visible one"
        );
        check(
            RoutePointAim.Pick(eye, dir, new[] { new PlacementPoint(100, 25, 100) }, 8192) == -1,
            "off-aim points beyond marker tolerance are untouched"
        );
        check(
            RoutePointAim.Pick(eye, new(0, 0, 0), new[] { new PlacementPoint(100, 0, 100) }, 8192) == -1,
            "invalid camera direction cannot delete a point"
        );
    }
}
