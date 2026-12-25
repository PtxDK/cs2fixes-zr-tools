using System.Globalization;
using System.Text.Json;
using Nvm.Routes;
using Nvm.ZRTools;

if (args.Length < 2)
{
    Console.Error.WriteLine("WaypointReview <map.draft.json> <output.draft.json> [trial folders...]");
    return 2;
}

CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
if (Path.GetFullPath(args[0]).Equals(Path.GetFullPath(args[1]), StringComparison.OrdinalIgnoreCase))
    throw new ArgumentException("Use a separate output draft for review.");
var input = File.ReadAllText(args[0]);
string map = JsonDocument.Parse(input).RootElement.GetProperty("map").GetString()!;
var draft = SavedRouteDraft.Parse(input, map);
var audit = new WaypointReview(draft.BuildGraph());
foreach (string folder in args.Skip(2))
{
    var snapshot = SavedRouteDraft.Parse(File.ReadAllText(Path.Combine(folder, "route.json")), map);
    if (WaypointPlan.Fingerprint(snapshot) != WaypointPlan.Fingerprint(draft))
        throw new InvalidDataException("Trial layout does not match the input.");
    // Per-run cutoffs live with the recording, outside of gameplay code.
    string cutoffFile = Path.Combine(folder, "review-until.txt");
    float cutoff = File.Exists(cutoffFile)
        ? float.Parse(File.ReadAllText(cutoffFile))
        : float.PositiveInfinity;
    var tracks = new Dictionary<int, List<FinishSample>>();
    foreach (string line in File.ReadLines(Path.Combine(folder, "observations.log")))
    {
        if (!line.StartsWith("[ZRCT] Z ", StringComparison.Ordinal))
            continue;
        var columns = line.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        float elapsed = float.Parse(columns[2]);
        if (elapsed >= cutoff)
            break;
        int id = int.Parse(columns[3]);
        if (!tracks.TryGetValue(id, out var samples))
            tracks[id] = samples = new();
        samples.Add(new(elapsed, float.Parse(columns[4]), float.Parse(columns[5]), float.Parse(columns[6])));
    }
    if (tracks.Count == 0)
        throw new InvalidDataException("No zombie samples.");
    foreach (var track in tracks.Values)
        audit.Observe(track);
}
var result = audit.Annotate(draft);
RouteDraftStorage.Save(args[1], JsonSerializer.Serialize(result, SavedRouteDraft.Json), map);
Console.WriteLine(
    $"{map} {result.Points.Count} points, {result.Points.Count(p => p.Quality!.Visits > 0)} observed"
);
var plan = audit.Propose(result);
File.WriteAllText(args[1] + ".proposals.json", JsonSerializer.Serialize(plan, SavedRouteDraft.Json));
if (plan.Moves.Count > 0)
{
    var candidate = plan.Apply(draft);
    RouteDraftStorage.Save(
        args[1] + ".candidate.json",
        JsonSerializer.Serialize(candidate, SavedRouteDraft.Json),
        map
    );
    Console.WriteLine($"Test waypoint #{plan.Moves[0].Point} in the candidate copy.");
}
else
    Console.WriteLine("No supported move. Ignore any candidate from a previous run.");
return 0;
