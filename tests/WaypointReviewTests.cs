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
}
