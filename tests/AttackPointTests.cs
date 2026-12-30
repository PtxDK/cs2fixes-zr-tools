using Nvm.Routes;

public static class AttackPointTests
{
    public static void Run(Action<bool, string> check)
    {
        check(
            AttackSpacing.YieldSlot(90 * 90, 18 * 18)
                && !AttackSpacing.YieldSlot(18 * 18, 90 * 90)
                && !AttackSpacing.YieldSlot(18 * 18, 18 * 18)
                && !AttackSpacing.YieldSlot(90 * 90, 40 * 40),
            "only a closer bot occupying the attack lane gets priority, ties cannot deadlock"
        );
        check(
            AttackSpacing.WorldBehindPanel("worldent", 44, 42)
                && AttackSpacing.WorldBehindPanel("worldspawn", 72, 71)
                && !AttackSpacing.WorldBehindPanel("worldent", 42, 42)
                && !AttackSpacing.WorldBehindPanel("worldent", 40, 42)
                && !AttackSpacing.WorldBehindPanel("func_breakable", 44, 42)
                && !AttackSpacing.WorldBehindPanel("func_door", 44, 42),
            "ignore only world geometry behind a missing panel, never a remaining board or door"
        );
        check(
            !RouteAttack.AllowObstacleRecovery(AttackPhase.Approach)
                && !RouteAttack.AllowObstacleRecovery(AttackPhase.Attack)
                && !RouteAttack.AllowObstacleRecovery(AttackPhase.Return)
                && RouteAttack.AllowObstacleRecovery(AttackPhase.Probe),
            "planned attack owns movement except during forward probe"
        );
        check(
            RouteAttack.FloorSearchDepth > 267.68f
                && !RouteAttack.KnifeHeight(-1821.97f, -1556.32f)
                && RouteAttack.KnifeHeight(-1821.97f, -1757.97f),
            "Jurassic Park high breakable needs lower knife contact"
        );
        foreach (var name in new[] { "func_physical_button", "func_rot_button", "momentary_rot_button" })
            check(
                RouteAttack.AutoDetectSurface(name, false, 0)
                    && RouteAttack.CrossedFace(0, 0, 0, 0, new(1, 1, 1, name)),
                "button can be used without crossing its wall " + name
            );
        check(
            RouteAttack.AutoDetectSurface("func_shatterglass", true, .05f)
                && BotNav.BreakableObstacle.Eligible("func_shatterglass", 100, true)
                && !RouteAttack.AutoDetectSurface("func_shatterglass", true, 1),
            "shatterglass walls only"
        );
        check(
            RouteAttack.RaisedBreakable("func_breakable", -1821.97f, -1556.32f)
                && !RouteAttack.RaisedBreakable("worldent", -1821.97f, -1556.32f)
                && !RouteAttack.RaisedBreakable("func_breakable", 0, 64),
            "raised Jurassic ladder target preserves breakable but excludes normal contacts and world"
        );
        GraphPoint Panel(float x, float y) =>
            new(x, y, 0, "attack", Attack: new AttackTarget(x, y + 54, 45, "func_breakable"));
        var row = new RouteGraph(
            new[] { Panel(0, 0), Panel(55, 0), Panel(132, 0), new GraphPoint(60, 140, 0) },
            new[] { new[] { 0, 1, 2, 3 } }
        );
        foreach (var entrance in new[] { 0, 1, 2 })
        {
            check(
                RouteAttack.RowCenter(row, entrance) == 1,
                "one physical queue center from every panel " + entrance
            );
            var rowPositions = RouteAttack.FrontRow(row, entrance).ToArray();
            check(
                rowPositions.Take(3).All(s => s.Slot == 0)
                    && rowPositions.Take(3).Select(s => s.Node).Order().SequenceEqual(new[] { 0, 1, 2 }),
                "straight positions at all three unnamed panels before angled slots " + entrance
            );
            check(
                RouteAttack.PassageExit(row, entrance) == 3,
                "open passage rejoins walk beyond complete panel row " + entrance
            );
        }
        check(
            !RouteAttack.AdjacentPanels(Panel(0, 0), Panel(0, 60))
                && !RouteAttack.AdjacentPanels(Panel(0, 0), Panel(55, 0) with { Z = 128 })
                && !RouteAttack.AdjacentPanels(Panel(0, 0), Panel(25, 0)),
            "front row excludes successive barriers, floors and overlapping contacts"
        );
        int ExitAt(float x, float y) =>
            RouteAttack.PassageExit(
                new RouteGraph(new[] { Panel(0, 0), new GraphPoint(x, y, 0) }, new[] { new[] { 0, 1 } }),
                0
            );
        check(
            ExitAt(110, 17) == -1 && ExitAt(-94, -22) == -1 && ExitAt(0, 54) == -1 && ExitAt(0, 96) == 1,
            "a clear side step or retreat cannot bypass a panel, a walk through the face can"
        );
        bool SideAt(float x, float y) =>
            RouteAttack.SidePanel(
                new RouteGraph(new[] { Panel(0, 0), new GraphPoint(x, y, 0) }, new[] { new[] { 0, 1 } }),
                0
            );
        check(
            SideAt(110, 17) && !SideAt(0, 96) && !RouteAttack.SidePanel(row, 0),
            "ignore the door behind a side panel, keep through-doors and rows interactive"
        );
        var fork = new RouteGraph(row.Points, new[] { new[] { 0, 1, 2, 3 }, new[] { 0, 3 } });
        check(
            RouteAttack.PassageExit(fork, 0) == -1 && RouteAttack.FrontRow(fork, 0).All(s => s.Node == 0),
            "doorway cannot pick a branch"
        );
        var button = new RouteGraph(
            new[]
            {
                Panel(0, 0),
                Panel(55, 0) with
                {
                    Attack = new AttackTarget(55, 54, 45, "func_button"),
                },
                new GraphPoint(55, 140, 0),
            },
            new[] { new[] { 0, 1, 2 } }
        );
        check(
            RouteAttack.PassageExit(button, 0) == -1 && RouteAttack.FrontRow(button, 0).All(s => s.Node == 0),
            "switch is never a door lane or a passage shortcut"
        );
        var offsets = AttackSpacing.GapOffsets().ToArray();
        check(
            offsets.Length == 16
                && offsets.Take(4).SequenceEqual(new[] { 16f, -16, 32, -32 })
                && offsets.Max(MathF.Abs) == 128,
            "door lane search alternates sides and stops at 128 units"
        );

        var occupied = new List<(float X, float Y)>();
        foreach (var (panel, slot) in RouteAttack.FrontRow(row, 0))
        {
            var spot = RouteAttack.PanelSlot(row.Points[panel], slot);
            if (occupied.All(p => Math.Pow(spot.X - p.X, 2) + Math.Pow(spot.Y - p.Y, 2) >= 38 * 38))
                occupied.Add(spot);
        }
        check(
            occupied.Count >= 5 && occupied.All(p => Math.Abs(p.Y - 20) < .01f),
            "spare attackers fill a parallel front without standing in existing lanes"
        );
        var frontBot = new AttackCycle();
        frontBot.Update(0, true, true, 100, false, false);
        check(frontBot.TryUse(), "front lane starts with one use");
        for (int i = 1; i <= 10; i++)
            frontBot.Update(i * .5f, true, true, 100 + i, false, false, productiveLane: true);
        check(
            frontBot.Phase == AttackPhase.Attack
                && frontBot.Swings == 0
                && frontBot.TryUse()
                && !frontBot.TryUse(),
            "a productive lane starts a new ten-swing batch without walking into allies"
        );
        frontBot.Update(6, true, true, 111, false, true, productiveLane: true);
        check(frontBot.Phase == AttackPhase.Complete, "a broken board releases even a productive attacker");
        var passageGraph = new RouteGraph(
            new[]
            {
                new GraphPoint(0, 0, 0),
                new GraphPoint(100, 0, 0, "attack", Attack: new AttackTarget(144, 0, 48, "func_breakable")),
                new GraphPoint(200, 0, 0),
                new GraphPoint(400, 0, 0),
            },
            new[] { new[] { 0, 1, 2, 3 } }
        );
        var passage = new GraphCursor(passageGraph, 0);
        passage.Observe(0, 0, 0, 24, 24, 24);
        passage.CompleteAttackPoint();
        passage.SealAttackPassage();
        passage.Observe(300, 0, 0, 24, 24, 24);
        check(
            passage.Observe(0, 0, 0, 24, 24, 24) == null && passage.TargetIndex == 2,
            "completed attack passage cannot rejoin its consumed approach by proximity"
        );
        check(
            passage.Observe(200, 0, 0, 24, 24, 24) != null && passage.TargetIndex == 3,
            "completed attack passage continues along the connected route"
        );
        check(
            passage.RecoverAt(0) && passage.TargetIndex == 0,
            "explicit stuck recovery can still backtrack across an attack checkpoint"
        );
        var face = new AttackTarget(265, 214, 60, "func_breakable");
        check(
            !RouteAttack.CrossedFace(288, 96, 319, 214, face),
            "sideways motion beside captured doorway cannot count as crossing its face"
        );
        check(
            RouteAttack.CrossedFace(240, 100, 319, 214, face),
            "crossing beyond marked door face permits passage validation"
        );
        check(
            RouteAttack.CrossedFace(319, 100, 319, 214, face with { EntityClass = "func_button" }),
            "button interactions do not require walking through their wall"
        );
        var tightAnchor = new PlacementPoint(0, 0, 823.52f);
        bool TightClear(PlacementPoint at) => at.Z >= 824.03f && at.Z + 54 < 880;
        PlacementSupport TightFloor(PlacementPoint a, PlacementPoint b) =>
            new(true, false, new(a.X, a.Y, 824.03f), 1);
        check(
            !RoutePlacementSearch.Find(tightAnchor, TightClear, TightFloor, _ => true).Success,
            "two-unit floor lift rejects the captured tight pipe clearance"
        );
        var tight = RoutePlacementSearch.Find(tightAnchor, TightClear, TightFloor, _ => true, .125f);
        check(
            tight.Success && Math.Abs(tight.Position.Z - 824.155f) < .01f,
            "crouch floor margin fits captured pipe without removing clearance checks"
        );
        check(
            !RoutePlacementSearch.Find(tightAnchor, _ => false, TightFloor, _ => true, .125f).Success,
            "crouch placement still rejects a solid hull"
        );
        check(
            !RoutePlacementSearch
                .Find(tightAnchor, TightClear, (a, b) => new(false, false, b, 1), _ => true, .125f)
                .Success,
            "crouch placement still requires floor support"
        );
        var lowAnchor = new PlacementPoint(43.80625f, -8506.277f, 968f);
        bool LowClear(PlacementPoint at) => at.X >= 27.8f && at.Z >= 968.03f && at.Z + 54 <= 1022.15f;
        PlacementSupport LowFloor(PlacementPoint a, PlacementPoint b) =>
            new(true, false, new(a.X, a.Y, 968.03125f), 1);
        var low = RoutePlacementSearch.Find(lowAnchor, LowClear, LowFloor, _ => true, .03125f);
        check(
            low.Success && low.Position.Z < 968.1f,
            "captured low roof accepts a full crouch hull without a two-unit lift"
        );
        var beside = RoutePlacementSearch.Find(
            lowAnchor with
            {
                X = 13.611906f,
            },
            LowClear,
            LowFloor,
            _ => true,
            .03125f
        );
        check(
            beside.Success && beside.Position.X >= 27.8f,
            "nearby floor beside wall can fit the crouching hull within a bounded 32-unit search"
        );
        check(
            !RoutePlacementSearch.Find(lowAnchor, LowClear, LowFloor, _ => false, .03125f).Success,
            "tight crouch placement still requires visibility"
        );
        check(
            RouteCrouch.LocalDrop(-60) && !RouteCrouch.LocalDrop(-120) && !RouteCrouch.LocalDrop(28),
            "local crouch exits allow captured 60-unit descent but reject unsafe long falls and climbs"
        );
        check(
            RouteCrouch.DroppedBelow(956, 896) && !RouteCrouch.DroppedBelow(956, 950),
            "crouch platform requirement releases after falling to the floor, not while still on top"
        );
        check(
            RoutePlacementSearch.PreferCrouch(new(0, 0, 0), new(0, -16, 2), new(0, 0, .03f)),
            "captured roof classification prefers crouching in place over shifting standing point sixteen units away"
        );
        check(
            !RoutePlacementSearch.PreferCrouch(new(0, 0, 0), new(0, 0, 2), new(0, 0, .03f)),
            "ordinary standing fit remains walk when no sideways escape was needed"
        );
        check(
            !RoutePlacementSearch.PreferCrouch(new(0, 0, 0), new(0, 16, 2), new(0, 16, .03f)),
            "equally displaced crouch fit does not override standing placement"
        );
        var crawlGraph = new RouteGraph(
            new[] { new GraphPoint(0, 0, 0, "crouch"), new GraphPoint(100, 0, 0), new GraphPoint(200, 0, 0) },
            new[] { new[] { 0, 1, 2 } }
        );
        var crawl = new GraphCursor(crawlGraph, 0);
        check(RouteCrouch.Required(crawlGraph, crawl), "crouch begins before reaching crouch marker");
        check(
            crawl.Observe(70, 0, 0, 192, 64, 192) == null,
            "crouch waypoint is not consumed from broad ordinary radius"
        );
        crawl.Observe(0, 0, 0, 192, 64, 192);
        check(RouteCrouch.Required(crawlGraph, crawl), "crouch stays active on outgoing leg");
        check(
            crawl.Observe(0, 0, 0, 192, 64, 192) == null,
            "normal exit after crouch requires close arrival"
        );
        crawl.Observe(100, 0, 0, 24, 24, 24);
        check(!RouteCrouch.Required(crawlGraph, crawl), "normal exit point ends crouch segment");
        check(
            RouteCrouch.Marker(0, 0, 0).Length == 6,
            "crouch marker displays a low roof and crouched figure"
        );
        var target = new AttackTarget(54, 0, 48, "func_breakable", "door");
        var graph = new RouteGraph(
            new[]
            {
                new GraphPoint(0, 0, 0, "attack", Attack: target),
                new GraphPoint(100, 0, 0, "attack", Attack: target),
                new GraphPoint(200, 0, 0),
            },
            new[] { new[] { 0, 1, 2 } }
        );
        check(
            graph.AttackGroups[0].SequenceEqual(new[] { 0, 1 })
                && graph.AttackGroups[1].SequenceEqual(new[] { 0, 1 })
                && graph.AttackGroups[2].Length == 0,
            "connected attack points group across several targets/positions"
        );
        var cursor = new GraphCursor(graph, 0);
        check(
            cursor.Observe(0, 0, 0, 192, 64, 192) == null,
            "attack node cannot be silently consumed by ordinary arrival"
        );
        cursor.CompleteAttackPoint();
        check(cursor.TargetIndex == 1, "attack completion retains graph continuation");
        var state = new AttackCycle();
        check(!state.TryUse(), "no use press before arriving at attack target");
        state.Update(0, true, true, 100, false, false);
        check(state.TryUse() && !state.TryUse(), "exactly one use press during first knife batch");
        for (int i = 1; i <= 9; i++)
            state.Update(i * .5f, true, true, 100 + i, false, false);
        check(
            state.Phase == AttackPhase.Attack && state.Swings == 9,
            "nine weapon attack cooldown advances keep attacking"
        );
        state.Update(5, true, true, 110, false, false);
        check(state.Phase == AttackPhase.Probe, "ten swings start a proceed attempt");
        check(!state.TryUse(), "proceed phase never presses use");
        state.Update(7, true, true, 110, false, false);
        check(state.Phase == AttackPhase.Probe, "proceed attempt gets time to move");
        state.Update(8, true, true, 110, false, false);
        check(state.Phase == AttackPhase.Return, "blocked proceed returns to the attack point");
        state.Update(9, true, true, 111, false, false);
        check(state.Phase == AttackPhase.Attack && state.Swings == 0, "return starts a fresh batch");
        check(
            state.TryUse() && !state.TryUse(),
            "returning to attack rearms exactly one use press for the new batch"
        );
        state.Update(10, true, false, 120, false, false);
        check(state.Swings == 0, "blocked teammate trace is never counted as a target swing");
        state.Update(11, true, true, 121, false, true);
        check(state.Phase == AttackPhase.Complete, "removed target releases the bot immediately");
        var occluded = new AttackCycle();
        occluded.Update(0, true, true, 10, false, false);
        for (int tick = 1; tick <= 80; tick++)
            occluded.Update(tick * .25f, true, false, 10, false, false);
        check(
            occluded.Phase == AttackPhase.Attack && occluded.Swings == 0,
            "twenty seconds blocked by teammates does not consume a clear-attack watchdog batch"
        );
        occluded.Update(20.25f, true, true, 11, false, false);
        check(
            occluded.Swings == 1 && occluded.TryUse(),
            "clear attack resumes after obstruction without losing batch"
        );
        var probe = new AttackCycle();
        probe.Update(0, true, true, 10, false, false);
        for (int tick = 1; tick <= 49; tick++)
            probe.Update(tick * .25f, true, true, 10, false, false);
        check(
            probe.Phase == AttackPhase.Probe,
            "attack watchdog probes after twelve clear attack seconds if weapon state cannot advance"
        );
        probe.Update(14, false, false, 10, true, false);
        check(probe.Phase == AttackPhase.Complete, "actual forward progress completes the point");
        check(
            RouteAttack.Passed(100, 0, 0, 0, 0, 0, 200, 0, 0)
                && !RouteAttack.Passed(-100, 0, 0, 0, 0, 0, 200, 0, 0),
            "proceed success requires forward rather than backward travel"
        );
        check(
            !RouteAttack.Passed(100, 0, 300, 0, 0, 0, 200, 0, 0),
            "a different floor cannot falsely complete passage"
        );
        check(
            !AttackSpacing.OwnSide(854, -5533, 830, -5496, 830, -5537)
                && AttackSpacing.OwnSide(857, -5461, 830, -5496, 830, -5537)
                && AttackSpacing.OwnSide(874, -5497, 830, -5496, 830, -5537),
            "Moria panel keeps center and outer stance only"
        );
        check(
            !AttackSpacing.OwnSide(859, -5504, 830, -5537, 830, -5496)
                && AttackSpacing.OwnSide(851, -5576, 830, -5537, 830, -5496),
            "Moria panel two mirrors stance selection"
        );
        var slots = Enumerable.Range(0, 3).Select(i => RouteAttack.Slot(0, 0, 54, 0, i)).ToArray();
        check(slots.All(p => p.X > 0), "attack slots stay on the accessible side of the marked face");
        check(
            slots
                .SelectMany(
                    (a, i) =>
                        slots
                            .Skip(i + 1)
                            .Select(b => MathF.Sqrt(MathF.Pow(a.X - b.X, 2) + MathF.Pow(a.Y - b.Y, 2)))
                )
                .All(d => d >= 36),
            "front attack slots have standing-body separation"
        );
        check(
            RouteAttack.AutoDetect("func_breakable", false)
                && RouteAttack.AutoDetect("prop_physics", true)
                && !RouteAttack.AutoDetect("prop_dynamic", false)
                && !RouteAttack.AutoDetect("player", true),
            "normal placer detects map attackables without converting decorative props or players"
        );
        check(
            RouteAttack.Marker(0, 0, 0, 0, target).Length >= 6,
            "attack marker contains crossed blades and a target link"
        );
        bool invalid = false;
        try
        {
            new RouteGraph(new[] { new GraphPoint(0, 0, 0, "attack") }, new[] { new[] { 0 } });
        }
        catch (InvalidOperationException)
        {
            invalid = true;
        }
        check(invalid, "attack point requires a finite saved target");
        var json =
            "{\"version\":2,\"map\":\"test\",\"points\":[{\"x\":0,\"y\":0,\"z\":0,\"movement\":\"attack\",\"attack\":{\"x\":54,\"y\":0,\"z\":48,\"entityClass\":\"func_breakable\",\"entityName\":\"door\"}}],\"routes\":[{\"id\":\"main\",\"points\":[0]}]}";
        check(
            RouteGraph.Parse(json, "test").Points[0].Attack == target,
            "attack target survives route JSON round trip"
        );
    }
}
