using CounterStrikeSharp.API.Core;
using Nvm.Routes;

namespace Nvm.ZRTools;

public sealed partial class ZRTools
{
    // Positions and creation metadata survive file compaction and movement-type edits.
    private sealed record NodeKey(float X, float Y, float Z, ulong Owner, DateTime Created);

    private static NodeKey KeyOf(SavedRoutePoint p) => new(p.X, p.Y, p.Z, p.AddedBy, p.AddedAtUtc);

    private sealed record LinkGap(string Route, int Order, bool Closed, NodeKey? Previous, NodeKey? Next);

    private sealed record OldWeight(NodeKey From, NodeKey To, double Percent);

    private sealed record Detachment(
        string Independent,
        string Selected,
        List<LinkGap> Gaps,
        List<OldWeight> Weights
    );

    private readonly Dictionary<NodeKey, Detachment> detachedStarts = new();

    private void ActivateAfterMove(CCSPlayerController p, string id)
    {
        routeInsertions.Remove(p.SteamID);
        quickMerges.Remove(p.SteamID);
        pendingRoutes.Remove(p.SteamID);
        editingRoutes[p.SteamID] = id;
        routeMarkersDirty = true;
    }

    private void DetachStart(CCSPlayerController p, SavedRouteDraft d, int node)
    {
        var routes = d.Routes!;
        var gaps = new List<LinkGap>();
        var affected = new HashSet<int> { node };
        NodeKey Key(int i) => KeyOf(d.Points[i]);
        for (int i = 0; i < routes.Count; i++)
        {
            var route = routes[i];
            int at = route.Points.IndexOf(node);
            if (at < 0)
                continue;
            if (route.Points.LastIndexOf(node) != at)
                throw new InvalidOperationException("This route visits the same node twice. Split it first.");
            if (at > 0)
                affected.Add(route.Points[at - 1]);
            gaps.Add(
                new(
                    route.Id,
                    i,
                    route.Closed,
                    at > 0 ? Key(route.Points[at - 1]) : null,
                    at + 1 < route.Points.Count ? Key(route.Points[at + 1]) : null
                )
            );
            routes[i] = route with
            {
                Points = RouteDetach.Without(route.Points, node).ToList(),
                Closed = route.Closed && at < route.Points.Count - 1,
            };
        }
        if (gaps.Count == 0)
            throw new InvalidOperationException("Select a point on a route.");
        routes.RemoveAll(r => r.Points.Count == 0);
        if (routes.Count >= 1024)
            throw new InvalidOperationException("Maximum route count reached.");
        string id = "route-" + Guid.NewGuid().ToString("N")[..8];
        routes.Add(new(id, new() { node }));
        var weights = d.Weights!.Where(w => affected.Contains(w.From))
            .Select(w => new OldWeight(Key(w.From), Key(w.To), w.Percent))
            .ToList();
        d.Weights!.RemoveAll(w => affected.Contains(w.From));
        var selected = gaps.FirstOrDefault(g => g.Route == editingRoutes.GetValueOrDefault(p.SteamID))
            ?? gaps[0];
        CommitEditor(d);
        detachedStarts[Key(node)] = new(id, selected.Route, gaps, weights);
        ActivateAfterMove(p, id);
        p.PrintToChat(
            ChatText.AdminPrefix
                + $"#{node + 1} X. Place the next point or cycle this one to restore its old links."
        );
    }

    private void RestoreStart(CCSPlayerController p, SavedRouteDraft d, int node, Detachment old)
    {
        var routes = d.Routes!;
        var key = KeyOf(d.Points[node]);
        var own = routes.FirstOrDefault(r => r.Id == old.Independent);
        if (own == null || own.Points[0] != node)
            throw new InvalidOperationException("The independent route changed. Nothing was restored.");
        int Find(NodeKey k)
        {
            int i = d.Points.FindIndex(v => KeyOf(v) == k);
            if (i < 0 || d.Points.FindLastIndex(v => KeyOf(v) == k) != i)
                throw new InvalidOperationException(
                    "A linked point changed or was deleted. No edits overwritten."
                );
            return i;
        }
        // Keep later additions as a separate path. Never roll back the entire map.
        own.Points.RemoveAt(0);
        if (own.Points.Count == 0)
            routes.Remove(own);
        foreach (var gap in old.Gaps)
        {
            int index = routes.FindIndex(r => r.Id == gap.Route);
            if (index < 0 && gap.Previous == null && gap.Next == null)
            {
                routes.Insert(Math.Min(gap.Order, routes.Count), new(gap.Route, new() { node }, gap.Closed));
                continue;
            }
            if (index < 0)
                throw new InvalidOperationException("Original route removed. Nothing was restored.");
            var route = routes[index];
            int at = RouteDetach.RestoreIndex(
                route.Points,
                gap.Previous == null ? null : Find(gap.Previous),
                gap.Next == null ? null : Find(gap.Next)
            );
            if (at < 0 || route.Points.Contains(node))
                throw new InvalidOperationException("Original connection edited. Nothing was overwritten.");
            route.Points.Insert(at, node);
            if (gap.Next == null)
                routes[index] = route with { Closed = gap.Closed };
        }
        if (routes.Count > 1024)
            throw new InvalidOperationException("Maximum route count reached.");
        foreach (var w in old.Weights)
        {
            int from = Find(w.From);
            if (d.Weights!.Any(v => v.From == from))
                throw new InvalidOperationException("Junction weights changed. Nothing was overwritten.");
        }
        foreach (var w in old.Weights)
            d.Weights!.Add(new(Find(w.From), Find(w.To), w.Percent));
        var graph = d.BuildGraph();
        if (graph.Next[node].Any(n => RouteInsertion.WouldLoop(graph.Next, node, n)))
            throw new InvalidOperationException("Restoring these links would create a loop.");
        CommitEditor(d);
        detachedStarts.Remove(key);
        ActivateAfterMove(p, old.Selected);
        var restored = routes.First(r => r.Id == old.Selected);
        int pos = restored.Points.IndexOf(node);
        if (pos + 1 < restored.Points.Count)
            routeInsertions[p.SteamID] = new()
            {
                Quick = true,
                RouteId = restored.Id,
                After = pos,
                Next = restored.Points[pos + 1],
                Expected = EditorSnapshot(d),
            };
        p.PrintToChat(ChatText.AdminPrefix + $"Restored #{node + 1} to its previous route connections.");
    }
}
