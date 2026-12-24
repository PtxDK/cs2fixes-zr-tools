#nullable enable
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Nvm.Routes;

public static class RouteDraftStorage
{
    public static string Normalize(string json, string map)
    {
        RouteGraph.Parse(json, map);
        var root = JsonNode.Parse(json)!.AsObject();
        if (root["version"]!.GetValue<int>() == 2)
        {
            var routes = root["routes"]!.AsArray();
            for (int i = routes.Count - 1; i >= 0; i--)
                if (routes[i]!["points"]!.AsArray().Count == 0)
                    routes.RemoveAt(i);
        }
        string normalized = root.ToJsonString(new JsonSerializerOptions { WriteIndented = true });
        return normalized;
    }

    public static void Save(string path, string json, string map)
    {
        string normalized = Normalize(json, map);
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        string temporary = path + ".tmp";
        File.WriteAllText(temporary, normalized + Environment.NewLine);
        File.Move(temporary, path, true);
    }
}
