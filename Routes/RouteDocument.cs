using System.Text.Json;
using System.Text.Json.Serialization;

namespace Nvm.Routes;

// Keep editing metadata in the file model. Bots only see the projected graph.
internal sealed record PointQuality(
    int Score,
    int Visits,
    int Exits,
    int Slow,
    int Blocked,
    int Bypassed,
    string[] Reasons
);

internal sealed record SavedRoutePoint(
    [property: JsonRequired] float X,
    [property: JsonRequired] float Y,
    [property: JsonRequired] float Z,
    float Yaw,
    ulong AddedBy,
    DateTime AddedAtUtc,
    string Movement = "walk",
    float? LadderYaw = null,
    AttackTarget? Attack = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] bool Win = false,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] PointQuality? Quality = null
);

internal sealed record SavedRoute(string Id, List<int> Points, bool Closed = false);

internal sealed record SavedWeight(
    [property: JsonRequired] int From,
    [property: JsonRequired] int To,
    [property: JsonRequired] double Percent
);

internal sealed record SavedRouteDraft(
    int Version,
    string Map,
    List<SavedRoutePoint> Points,
    List<SavedRoute>? Routes = null,
    List<SavedWeight>? Weights = null
)
{
    public static readonly JsonSerializerOptions Json = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true,
    };

    public static SavedRouteDraft Parse(string json, string map)
    {
        var draft = JsonSerializer.Deserialize<SavedRouteDraft>(json, Json);
        if (draft == null || draft.Version is not (1 or 2) || draft.Map != map || draft.Points == null)
            throw new InvalidOperationException("Unsupported route version or map mismatch.");
        if (draft.Version == 1)
            draft = draft with
            {
                Version = 2,
                Routes = new() { new("main", Enumerable.Range(0, draft.Points.Count).ToList()) },
            };
        return draft with { Weights = draft.Weights ?? new() };
    }

    public RouteGraph BuildGraph()
    {
        if (Routes == null || Routes.Count > 1024)
            throw new InvalidOperationException("Missing or excessive routes.");
        var names = new HashSet<string>();
        foreach (var route in Routes)
        {
            if (route?.Points == null || string.IsNullOrWhiteSpace(route.Id) || !names.Add(route.Id))
                throw new InvalidOperationException("Every route needs points and a unique ID.");
        }
        if (Routes.SelectMany(route => route.Points).Distinct().Count() != Points.Count)
            throw new InvalidOperationException("Unreferenced route point.");
        var points = Points
            .Select(p => new GraphPoint(p.X, p.Y, p.Z, p.Movement ?? "walk", p.LadderYaw, p.Attack))
            .ToArray();
        return new RouteGraph(
            points,
            Routes.Select(r => r.Points.ToArray()),
            Weights?.Select(w => (w.From, w.To, w.Percent))
        )
        {
            FinishIndex = Points.FindIndex(p => p.Win),
        };
    }
}
