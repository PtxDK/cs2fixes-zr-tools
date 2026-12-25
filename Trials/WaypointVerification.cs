using System.Text.Json;
using System.Text.Json.Nodes;
using Nvm.Routes;

namespace Nvm.ZRTools;

internal static class WaypointVerification
{
    internal static bool Complete(int[] roster, int actor, IEnumerable<int> tracked, IEnumerable<int> winners)
    {
        var zombies = roster.ToHashSet();
        return roster.Length == 31
            && zombies.Remove(actor)
            && zombies.Count == 30
            && zombies.SetEquals(tracked)
            && zombies.SetEquals(winners);
    }

    // Only patch metadata so unknown editor fields, coordinates and scores survive.
    internal static string? Upgrade(string json, WorkshopRevision current)
    {
        var root = JsonNode.Parse(json)!;
        var points = root is JsonArray ct ? ct : root["points"]!.AsArray();
        var options = SavedRouteDraft.Json;
        bool changed = false;
        foreach (var point in points)
        {
            var previous = point!["mapVersion"]?.Deserialize<WaypointVersion>(options);
            var next = WaypointVersion.Verify(previous, current);
            if (next == previous)
                continue;
            point["mapVersion"] = JsonSerializer.SerializeToNode(next, options);
            changed = true;
        }
        return changed ? root.ToJsonString(options) : null;
    }
}
