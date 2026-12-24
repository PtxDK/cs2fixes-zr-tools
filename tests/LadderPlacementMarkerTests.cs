using Nvm.Routes;
using Nvm.ZRTools;

public static class LadderPlacementMarkerTests
{
    public static void Run(Action<bool, string> check)
    {
        check(
            LadderPointDetection.SameFace(10, -5, 0)
                && LadderPointDetection.SameFace(24, 0, 0)
                && !LadderPointDetection.SameFace(20, 20, 0),
            "ladder behind a breakable must coincide with the aimed face"
        );
        check(
            LadderPointDetection.IsLadder(true, false, false, 0, true),
            "recorded vertical ladder collision selects climb point"
        );
        check(
            !LadderPointDetection.IsLadder(true, false, false, 0, false),
            "ordinary vertical wall never becomes a ladder point"
        );
        check(
            !LadderPointDetection.IsLadder(true, false, false, 1, true),
            "horizontal ladder landing remains normal floor placement"
        );
        check(
            !LadderPointDetection.IsLadder(false, false, false, 0, true)
                && !LadderPointDetection.IsLadder(true, true, false, 0, true)
                && !LadderPointDetection.IsLadder(true, false, true, 0, true),
            "misses, embedded rays and players cannot auto-create climb instructions"
        );
        check(
            LadderPointDetection.IsLadder(true, false, false, .7071f, true),
            "verified inclined ladder face is not mistaken for ordinary floor"
        );
        check(
            !LadderPointDetection.IsLadder(true, false, false, .99f, true),
            "nearly horizontal ladder landing stays a floor point"
        );
        var lines = RouteLadderMarker.Lines(10, 20, 30, 90);
        check(lines.Length == 6, "ladder marker has exactly six lines");
        check(
            lines.Count(l => l.Z1 != l.Z2) == 2 && lines.Count(l => l.Z1 == l.Z2) == 4,
            "ladder marker has two rails and four rungs"
        );
        check(
            lines.Where(l => l.Z1 != l.Z2).All(l => Math.Abs(l.Z2 - l.Z1) == 28)
                && lines.All(l => Math.Abs(l.Y1 - 20) < .001f && Math.Abs(l.Y2 - 20) < .001f),
            "small ladder marker is upright and aligned to its climbing face"
        );
        check(
            lines
                .Where(l => l.Z1 == l.Z2)
                .All(l =>
                    Math.Abs(Math.Sqrt(Math.Pow(l.X2 - l.X1, 2) + Math.Pow(l.Y2 - l.Y1, 2)) - 16) < .001
                ),
            "ladder marker rungs are sixteen units wide"
        );
        var g = new RouteGraph(
            new[]
            {
                new GraphPoint(0, 0, 0, "ladder", 90),
                new GraphPoint(0, 0, 100),
                new GraphPoint(100, 0, 100),
            },
            new[] { new[] { 0, 1 }, new[] { 0, 2 } }
        );
        var active = RouteMarkerSelection.Edges(new[] { 0, 1 }, g.Next, g.Points);
        check(
            active.Contains(new(0, -2)) && active.Count(e => e.From == 0 && e.To == -2) == 1,
            "shared ladder junction gets one selected ladder icon"
        );
        check(
            RouteMarkerSelection.Visible(true, active.Contains(new(0, -2)), true)
                && !RouteMarkerSelection.Visible(true, true, false),
            "ladder icon keeps private selected-route color filtering"
        );
        var link = RouteConnection.Between(0, 0, 0, 100, 0, 0)!.Value;
        check(
            link.X1 == 16 && link.X2 == 84 && link.Z1 == 12 && link.Z2 == 12,
            "thin path link leaves space around both point icons"
        );
        var climbLink = RouteConnection.Between(0, 0, 0, 0, 0, 100)!.Value;
        check(climbLink.Z1 == 28 && climbLink.Z2 == 96, "path links show real vertical ladder connections");
        check(
            RouteConnection.Between(0, 0, 0, 0, 0, 0) == null,
            "overlapping points do not create invalid beam geometry"
        );
    }
}
