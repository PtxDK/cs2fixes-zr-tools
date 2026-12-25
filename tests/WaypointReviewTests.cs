using Nvm.Routes;
using Nvm.ZRTools;

internal static class WaypointReviewTests
{
    public static void Run(Action<bool, string> check)
    {
        static WaypointReview Linear(string mode = "walk") =>
            new(
                new RouteGraph(
                    [
                        new(0, 0, 0, mode, Attack: mode == "attack" ? new(32, 0, 20) : null),
                        new(300, 0, 0),
                        new(600, 0, 0),
                    ],
                    [
                        [0, 1, 2],
                    ]
                )
            );
        TestProposals(check);
        var review = Linear();
        check(review.Grade(0).Reasons.Contains("unobserved"), "geometry alone has no trial coverage");
        review.Observe([new(0, 0, 0, 0), new(.5f, 150, 0, 0), new(1, 300, 0, 0), new(1.5f, 0, 0, 0)]);
        check(
            review.Grade(0) is { Visits: 1, Exits: 1, Slow: 0, Blocked: 0 },
            "one vote per bot even after a return"
        );
        var stalled = Enumerable.Range(0, 25).Select(n => new FinishSample(n * .5f, 0, 0, 0)).ToArray();
        for (int i = 0; i < 10; i++)
            review.Observe(stalled);
        check(
            review.Grade(0).Blocked == 10 && review.Grade(0).Score < 50,
            "repeated blocked approaches lower quality"
        );
        foreach (var mode in new[] { "ride", "attack", "wait", "stack" })
        {
            var hold = Linear(mode);
            hold.Observe(stalled);
            check(hold.Grade(0).Blocked == 0, "deliberate " + mode + " cannot be a time failure");
        }
        var interrupted = Linear();
        interrupted.Observe([new(0, 0, 0, 0), new(.5f, 1000, 0, 0), new(1, 300, 0, 0)]);
        interrupted.Observe([new(0, 0, 0, 0), new(3, 300, 0, 0)]);
        interrupted.Observe([new(0, 0, 0, 100)]);
        check(
            interrupted.Grade(0) is { Visits: 2, Exits: 0, Blocked: 0 },
            "ignore other floors, gaps, transfers and partial attempts"
        );
        var shortcut = Linear();
        shortcut.Observe([new(0, 0, 0, 0), new(.5f, 150, 0, 0), new(1, 465, 0, 0), new(1.5f, 600, 0, 0)]);
        check(
            shortcut.Grade(0) is { Bypassed: 1, Blocked: 0, Exits: 0 },
            "a skipped node is not a blocked leg or a successful exit"
        );
        var fork = new WaypointReview(
            new RouteGraph(
                [new(0, 0, 0), new(300, 0, 0), new(0, 300, 0)],
                [
                    [0, 1],
                    [0, 2],
                ]
            )
        );
        fork.Observe([new(0, 0, 0, 0), new(.5f, 0, 300, 0)]);
        check(fork.Grade(0).Exits == 1, "any real junction exit counts");
    }

    private static void TestProposals(Action<bool, string> check)
    {
        SavedRoutePoint Walk(float x) => new(x, 0, 0, 0, 0, default);
        var draft = new SavedRouteDraft(
            2,
            "fixture",
            [Walk(0), Walk(300), Walk(600)],
            [new("main", [0, 1, 2])],
            new()
        );
        var graph = draft.BuildGraph();
        var reviewer = new WaypointReview(graph);
        for (int i = 0; i < 8; i++)
        {
            var stalled = Enumerable
                .Range(0, 27)
                .Select(n => new FinishSample(n * .5f, n == 0 ? 0 : 300, 0, 0))
                .ToArray();
            reviewer.Observe(stalled);
        }
        check(
            reviewer.Propose(reviewer.Annotate(draft)).Moves.Count == 0,
            "never propose an untraversed point"
        );
        for (int i = 0; i < 3; i++)
            reviewer.Observe([new(0, 0, 0, 0), new(.5f, 300, 24 + i, 1), new(1, 600, 0, 0)]);
        var plan = reviewer.Propose(reviewer.Annotate(draft));
        var candidate = plan.Apply(draft);
        check(
            candidate.Points[1].Y == 24 && draft.Points[1].Y == 0 && candidate.Points[1].Z == 0,
            "supported single move leaves original intact"
        );
        check(
            !WaypointReview.CanMove(graph, 1, 600, 0) && !WaypointReview.CanMove(graph, 1, 300, float.NaN),
            "reject unsafe moves"
        );
        check(
            !WaypointReview.CanMove(graph, 0, 0, 24) && !WaypointReview.CanMove(graph, 2, 600, 24),
            "preserve endpoints"
        );
        foreach (var mode in new[] { "jump", "crouch", "wait", "try", "lock", "slow", "ride", "stack" })
        {
            var copy = draft with { Points = draft.Points.ToList() };
            copy.Points[1] = copy.Points[1] with { Movement = mode };
            check(!WaypointReview.CanMove(copy.BuildGraph(), 1, 300, 24), "protect " + mode);
        }
        bool stale = false;
        try
        {
            plan.Apply(candidate);
        }
        catch (InvalidDataException)
        {
            stale = true;
        }
        check(stale, "reject proposal after a layout change");
        var finish = new RouteGraph(
            graph.Points,
            [
                [0, 1, 2],
            ]
        )
        {
            FinishIndex = 1,
        };
        var fork = new RouteGraph(
            graph.Points,
            [
                [0, 1, 2],
                [1, 0],
            ]
        );
        check(
            !WaypointReview.CanMove(finish, 1, 300, 24) && !WaypointReview.CanMove(fork, 1, 300, 24),
            "protect WIN and branches"
        );
        var serialized = System.Text.Json.JsonSerializer.Serialize(
            reviewer.Annotate(draft),
            SavedRouteDraft.Json
        );
        check(
            SavedRouteDraft.Parse(serialized, draft.Map).Points[1].Quality!.Blocked == 8,
            "grade metadata roundtrips"
        );
    }
}
