#nullable enable
namespace Nvm.Routes;

public readonly record struct RouteMarkerEdge(int From, int To);

internal enum MarkerMode
{
    Off,
    Markers,
    Details,
}

public static class RouteMarkerSelection
{
    internal static MarkerMode Next(MarkerMode mode) =>
        mode switch
        {
            MarkerMode.Off => MarkerMode.Markers,
            MarkerMode.Markers => MarkerMode.Details,
            _ => MarkerMode.Off,
        };

    internal static string Describe(MarkerMode mode) =>
        mode switch
        {
            MarkerMode.Markers => "Markers without numbers",
            MarkerMode.Details => "Markers with numbers and versions",
            _ => "Markers off",
        };

    public static HashSet<RouteMarkerEdge> Edges(
        IEnumerable<int> selected,
        int[][] outgoing,
        IReadOnlyList<GraphPoint>? metadata = null
    )
    {
        var points = selected.ToArray();
        var result = new HashSet<RouteMarkerEdge>();
        for (int i = 1; i < points.Length; i++)
            if (outgoing[points[i - 1]].Contains(points[i]))
                result.Add(new(points[i - 1], points[i]));
        foreach (int point in points)
        {
            if (outgoing[point].Length == 0)
                result.Add(new(point, -1));
            if (metadata != null && metadata[point].Movement == "attack")
                result.Add(new(point, -3));
            if (metadata != null && metadata[point].Movement == "ladder")
                result.Add(new(point, -2));
        }
        return result;
    }

    public static bool PointSelected(IEnumerable<RouteMarkerEdge> edges, int point) =>
        edges.Any(e => e.From == point || e.To == point);

    public static bool CanView(ulong steamId, bool adminEnabled, ulong sharedWith) =>
        steamId != 0 && (adminEnabled || sharedWith == steamId);

    public static bool Visible(bool optedIn, bool selected, bool activeOverlay) =>
        optedIn && selected == activeOverlay;
}
