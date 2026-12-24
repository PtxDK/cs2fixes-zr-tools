using Nvm.Routes;

public static class InsertionDeletionTests
{
    public static void Run(Action<bool, string> check)
    {
        RouteGraph Graph(int[][] routes, int count) =>
            new(Enumerable.Range(0, count).Select(i => new GraphPoint(i * 100, 0, 0)).ToArray(), routes);
        (RouteDeletionPlan Plan, Dictionary<int, int> Map) Delete(int[][] routes, int count, int removed)
        {
            var plan = RouteDeletion.Plan(Graph(routes, count), routes, removed);
            return (
                plan,
                plan.KeptPoints.Select((old, index) => (old, index)).ToDictionary(x => x.old, x => x.index)
            );
        }
        check(
            RouteInsertion.RemoteFromSegment(new(0, 0, 0), new(100, 0, 0), 4000, 4000, 0),
            "start separate route after unrelated teleport"
        );
        check(
            !RouteInsertion.RemoteFromSegment(new(0, 0, 0), new(100, 0, 0), 100, 1024, 0),
            "keep insertion on threshold"
        );
        check(
            RouteInsertion.RemoteFromSegment(new(0, 0, 0), new(100, 0, 0), 100, 1025, 0),
            "separate route beyond threshold"
        );
        check(
            !RouteInsertion.RemoteFromSegment(new(0, 0, 0), new(0, 0, 5000), 0, 0, 2500),
            "allow insertion along vertical travel"
        );
        var merged = new[] { new[] { 151, 152 }, new[] { 152, 21 }, new[] { 21, 22 } };
        var exit = RouteInsertion.Continuations(merged, 152).Single();
        var inserted = RouteInsertion.Plan(merged, exit.Route, exit.After, 153);
        check(
            inserted.Routes[1].SequenceEqual(new[] { 152, 153, 21 })
                && inserted.Routes[0].SequenceEqual(merged[0])
                && inserted.Routes[2].SequenceEqual(merged[2]),
            "Jurassic Park inserts after 153 before ladder 22 without bypassing the new point"
        );
        check(
            RouteInsertion.Continuations(new[] { new[] { 1, 2 }, new[] { 1, 3 } }, 1).Length == 2,
            "multiple exits require explicit segment selection"
        );
        check(RouteInsertion.Continuations(merged, 22).Length == 0, "terminal point has no continuation");
        var routes = new[] { new[] { 0, 1, 2, 3, 4 } };
        var del = Delete(routes, 5, 2);
        var cursor = RouteInsertionDeletion.Rebase(routes[0], 1, 2, del.Map)!.Value;
        check(
            cursor.After == 1 && cursor.Next == 2,
            "deleting immediate successor retains insertion anchor and next surviving point"
        );
        check(
            del.Plan.Routes[0].SequenceEqual(new[] { 0, 1, 2, 3 }),
            "deletion connects selected anchor to point beyond deleted successor"
        );
        var first = RouteInsertion.Plan(del.Plan.Routes, 0, cursor.After, 4);
        check(
            first.Routes[0].SequenceEqual(new[] { 0, 1, 4, 2, 3 }),
            "insert after successor deletion preserves the full remaining suffix"
        );
        var second = RouteInsertion.Plan(first.Routes, 0, cursor.After + 1, 5);
        check(
            second.Routes[0].SequenceEqual(new[] { 0, 1, 4, 5, 2, 3 }),
            "multiple new points remain inserted before the surviving continuation"
        );
        var earlier = Delete(routes, 5, 0);
        var shifted = RouteInsertionDeletion.Rebase(routes[0], 2, 0, earlier.Map)!.Value;
        check(
            shifted.After == 1 && shifted.Next == 2,
            "deleting earlier point remaps both cursor offset and point IDs"
        );
        var anchorDel = Delete(routes, 5, 2);
        var earlierAnchor = RouteInsertionDeletion.Rebase(routes[0], 2, 2, anchorDel.Map)!.Value;
        check(
            earlierAnchor.After == 1 && earlierAnchor.Next == 2,
            "deleting last inserted anchor resumes from previous surviving point"
        );
        check(
            RouteInsertionDeletion.Rebase(routes[0], 0, 0, earlier.Map) == null,
            "deleting the original first anchor safely ends insertion"
        );
        var terminal = Delete(new[] { new[] { 0, 1 } }, 2, 1);
        var end = RouteInsertionDeletion.Rebase(new[] { 0, 1 }, 0, 1, terminal.Map)!.Value;
        check(end.After == 0 && end.Next == -1, "deleting terminal successor explicitly reports append mode");
        var repeated = new[] { new[] { 0, 1, 2, 1, 3 } };
        var repeatDel = Delete(repeated, 4, 2);
        var repeatCursor = RouteInsertionDeletion.Rebase(repeated[0], 3, 2, repeatDel.Map)!.Value;
        check(
            repeatCursor.After == 1 && repeatCursor.Next == 2,
            "collapsed repeated points retain the selected occurrence mapping"
        );
        var loop = new[] { new[] { 0, 1, 2, 0 } };
        var loopDel = Delete(loop, 3, 2);
        var loopCursor = RouteInsertionDeletion.Rebase(loop[0], 1, 2, loopDel.Map)!.Value;
        check(loopCursor.After == 1 && loopCursor.Next == 0, "loop continuation survives point deletion");
        var branch = new[] { new[] { 0, 1 }, new[] { 1, 2, 3 } };
        var branchDel = Delete(branch, 4, 1);
        var rebasedMerge = RouteInsertionDeletion.Rebase(branch[0], 0, 1, branchDel.Map)!.Value;
        var contracted = branchDel.Plan.Routes.Concat(branchDel.Plan.Connections).ToArray();
        var candidates = RouteInsertion.Candidates(contracted, 0);
        check(
            rebasedMerge.Next == -1 && candidates.Select(c => c.Next).Distinct().SequenceEqual(new[] { 1 }),
            "deleted merge endpoint exposes its unique cross-route continuation"
        );
        var junction = new[] { new[] { 0, 1 }, new[] { 1, 2 }, new[] { 1, 3 } };
        var junctionDel = Delete(junction, 4, 1);
        check(
            RouteInsertion
                .Candidates(junctionDel.Plan.Routes.Concat(junctionDel.Plan.Connections).ToArray(), 0)
                .Select(c => c.Next)
                .Distinct()
                .Count() == 2,
            "deleting split junction preserves both branches without guessing one"
        );
        var sideRoutes = new[] { new[] { 0, 1, 2, 3 }, new[] { 4, 5 } };
        var unrelated = Delete(sideRoutes, 6, 4);
        check(
            RouteInsertionDeletion.Rebase(sideRoutes[0], 1, 4, unrelated.Map)!.Value
                == new RebasedInsertion(1, 2),
            "deletion on another route leaves insertion gap intact"
        );
        var twice = Delete(del.Plan.Routes, 4, 2);
        var nextDelete = RouteInsertionDeletion.Rebase(del.Plan.Routes[0], cursor.After, 2, twice.Map)!.Value;
        check(
            nextDelete.Next == 2 && twice.Plan.Routes[0].SequenceEqual(new[] { 0, 1, 2 }),
            "repeated successor deletions retain the next surviving continuation"
        );
        check(
            RouteInsertionDeletion.ShouldReopen(true, 2, 2, 0),
            "deleting a true closed endpoint reopens append mode"
        );
        check(
            !RouteInsertionDeletion.ShouldReopen(true, 2, 1, 0),
            "unrelated deletion cannot reopen another finished route"
        );
        check(
            !RouteInsertionDeletion.ShouldReopen(true, 2, 2, 2),
            "deleted split endpoint retains explicit continuation selection"
        );
    }
}
