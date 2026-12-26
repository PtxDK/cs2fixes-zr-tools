using System.Text.Json;
using CounterStrikeSharp.API.Core;
using Nvm.Routes;

namespace Nvm.ZRTools;

public sealed partial class ZRTools
{
    private sealed class InsertionCursor
    {
        public required string RouteId,
            Expected;
        public int After,
            Next;
        public bool Quick;
        public readonly List<(string Before, int After)> History = new();
    }

    private readonly Dictionary<ulong, InsertionCursor> routeInsertions = new();

    private string EditorSnapshot(SavedRouteDraft draft) => JsonSerializer.Serialize(draft, RouteJson);

    private SavedRouteDraft ReadInsertion(CCSPlayerController p, InsertionCursor cursor)
    {
        var d = ReadEditor();
        if (EditorSnapshot(d) != cursor.Expected)
        {
            routeInsertions.Remove(p.SteamID);
            throw new InvalidOperationException(
                "Routes changed since insertion started. Aim at the gap and start insertion again."
            );
        }
        return d;
    }

    private void StartInsertion(CCSPlayerController p) => EditSafe(p, () =>
        {
            var d = ReadEditor();
            int point = AimedSavedRoutePoint(p, d);
            if (point < 0)
                throw new InvalidOperationException("Aim within 64 units of an existing point.");
            int preferred = editingRoutes.TryGetValue(p.SteamID, out var selected)
                ? d.Routes!.FindIndex(r => r.Id == selected)
                : -1;
            var candidates = RouteInsertion.Candidates(
                d.Routes!.Select(r => r.Points.ToArray()).ToArray(),
                point,
                preferred
            );
            if (candidates.Length == 0)
                throw new InvalidOperationException(
                    "That point has no next point on any route. Choose an earlier point or append normally."
                );
            string snapshot = EditorSnapshot(d);
            if (candidates.Length == 1)
            {
                var match = candidates[0];
                BeginInsertion(p, d.Routes![match.Route].Id, match.After, snapshot);
                return;
            }
            if (api == null)
                throw new InvalidOperationException(
                    "Several route segments match. Use the route editor menu to choose one."
                );
            var menu = api.CreateMenuWithBack($"Point #{point + 1}: choose route segment", "zr_tools", p);
            foreach (var match in candidates)
            {
                string id = d.Routes![match.Route].Id;
                int after = match.After;
                api.AddMenuOption(menu, $"{id}: occurrence {after + 1} -> point #{match.Next + 1}", a =>
                    EditSafe(a, () => BeginInsertion(a, id, after, snapshot))
                );
            }
            api.OpenMenu(menu, p);
        });

    private void BeginInsertion(CCSPlayerController p, string id, int after, string snapshot)
    {
        var d = CheckedEditor(snapshot);
        var route = d.Routes!.FirstOrDefault(r => r.Id == id)
            ?? throw new InvalidOperationException("Route no longer exists.");
        if (after < 0 || after >= route.Points.Count - 1)
            throw new InvalidOperationException("That segment no longer exists.");
        ResetCycle(p.SteamID);
        routeInsertions[p.SteamID] = new()
        {
            RouteId = id,
            After = after,
            Next = route.Points[after + 1],
            Expected = EditorSnapshot(d),
        };
        pendingRoutes.Remove(p.SteamID);
        editingRoutes[p.SteamID] = id;
        p.PrintToChat(
            ChatText.AdminPrefix
                + $"Inserting after point #{route.Points[after] + 1}, before #{route.Points[after + 1] + 1}. Use your add-point bind; the rest of the route stays connected."
        );
        if (api != null)
            api.OpenMenu(RouteEditorMenu(p), p);
    }

    private void FinishInsertion(CCSPlayerController p)
    {
        if (!CanManage(p))
            return;
        routeInsertions.Remove(p.SteamID);
        p.PrintToChat(ChatText.AdminPrefix + "Finished inserting points. Normal append mode restored.");
    }

    private void AddInsertionPoint(
        CCSPlayerController p,
        InsertionCursor cursor,
        bool ladder = false,
        bool attack = false,
        bool crouch = false
    )
    {
        var d = ReadInsertion(p, cursor);
        int routeIndex = d.Routes!.FindIndex(r => r.Id == cursor.RouteId);
        if (routeIndex < 0)
            throw new InvalidOperationException("Selected route no longer exists.");
        var route = d.Routes[routeIndex];
        var graph = d.BuildGraph();
        var view = GetRouteAimView(p);
        var ride = ladder || attack || crouch ? null : PickRide(view);
        var (picked, attackPick) =
            ride == null ? PickRouteInteraction(view, ladder, attack, crouch) : (null, null);
        attack = attackPick != null;
        WarnRaisedAttack(p, attackPick);
        ladder = picked != null;
        var at = attackPick?.Stand ?? picked?.Position ?? AimFloor(view);
        int point = NearPoint(d, at, 32, route.Points.ToHashSet());
        bool explicitCrouch = crouch;
        if (point < 0 && !ladder && !attack)
        {
            at = FitRouteMovement(view, at, ref crouch);
            point = NearPoint(d, at, 32, route.Points.ToHashSet());
        }
        if (
            point < 0
            && RouteInsertion.RemoteFromSegment(
                graph.Points[route.Points[cursor.After]],
                graph.Points[cursor.Next],
                at.X,
                at.Y,
                at.Z
            )
        )
        {
            // Save the first point and its independent route together before changing the editor selection.
            if (d.Routes.Count >= 1024)
                throw new InvalidOperationException("Maximum route count reached.");
            if (d.Points.Count >= 4096)
                throw new InvalidOperationException("Maximum point count reached.");
            string newId = "route-" + Guid.NewGuid().ToString("N")[..8];
            point = d.Points.Count;
            d.Points.Add(
                new(
                    at.X,
                    at.Y,
                    at.Z,
                    view.Angles.Y,
                    p.SteamID,
                    DateTime.UtcNow,
                    ride != null ? "ride"
                        : attack ? "attack"
                        : ladder ? "ladder"
                        : crouch ? "crouch"
                        : "walk",
                    picked?.Yaw,
                    attackPick?.Target,
                    MapVersion: CurrentPlacement(),
                    Ride: ride
                )
            );
            d.Routes.Add(new(newId, new() { point }));
            CommitEditor(d);
            routeInsertions.Remove(p.SteamID);
            quickMerges.Remove(p.SteamID);
            pendingRoutes.Remove(p.SteamID);
            editingRoutes[p.SteamID] = newId;
            routeMarkersDirty = true;
            p.PrintToChat(
                ChatText.AdminPrefix
                    + $"Started a separate route at #{point + 1}. The previous segment is unchanged."
            );
            return;
        }
        if (explicitCrouch && point >= 0)
        {
            SetCrouchPoint(p, d, point);
            return;
        }
        if (ladder && point >= 0 && d.Points[point].Movement != "ladder")
            throw new InvalidOperationException(
                "A normal point already exists there. Aim a little farther up the ladder for a new climb point."
            );
        if (attack && point >= 0)
        {
            SetAttackPoint(p, d, point, attackPick!.Target);
            return;
        }
        if (point == cursor.Next)
        {
            FinishInsertion(p);
            return;
        }
        if (!ladder && point == route.Points[cursor.After])
        {
            CycleWaypoint(p, d, point);
            return;
        }
        if (point == route.Points[cursor.After])
            throw new InvalidOperationException("That is already the last inserted/starting point.");
        if (
            point >= 0
            && (
                route.Points.Contains(point)
                || RouteInsertion.WouldLoop(graph.Next, route.Points[cursor.After], point)
                || RouteInsertion.WouldLoop(graph.Next, point, cursor.Next)
            )
        )
            throw new InvalidOperationException(
                "That insertion would loop back. Aim directly at the marker to select it."
            );
        if (
            point < 0
            && cursor.Quick
            && !route.Closed
            && cursor.After == route.Points.Count - 2
            && graph.Next[cursor.Next].Length == 0
            && RouteInsertion.BeyondEnd(
                graph.Points[route.Points[cursor.After]],
                graph.Points[cursor.Next],
                at.X,
                at.Y,
                at.Z
            )
        )
        {
            if (d.Points.Count >= 4096)
                throw new InvalidOperationException("Maximum point count reached.");
            point = d.Points.Count;
            d.Points.Add(
                new(
                    at.X,
                    at.Y,
                    at.Z,
                    view.Angles.Y,
                    p.SteamID,
                    DateTime.UtcNow,
                    ride != null ? "ride"
                        : attack ? "attack"
                        : ladder ? "ladder"
                        : crouch ? "crouch"
                        : "walk",
                    picked?.Yaw,
                    attackPick?.Target,
                    MapVersion: CurrentPlacement(),
                    Ride: ride
                )
            );
            route.Points.Add(point);
            CommitEditor(d);
            routeInsertions.Remove(p.SteamID);
            p.PrintToChat(
                ChatText.AdminPrefix + $"Extended past endpoint #{cursor.Next + 1} to #{point + 1}."
            );
            return;
        }
        if (point < 0)
        {
            if (d.Points.Count >= 4096)
                throw new InvalidOperationException("Maximum point count reached.");
            point = d.Points.Count;
            d.Points.Add(
                new(
                    at.X,
                    at.Y,
                    at.Z,
                    view.Angles.Y,
                    p.SteamID,
                    DateTime.UtcNow,
                    ride != null ? "ride"
                        : attack ? "attack"
                        : ladder ? "ladder"
                        : crouch ? "crouch"
                        : "walk",
                    picked?.Yaw,
                    attackPick?.Target,
                    MapVersion: CurrentPlacement(),
                    Ride: ride
                )
            );
        }
        var plan = RouteInsertion.Plan(
            d.Routes.Select(r => r.Points.ToArray()).ToArray(),
            routeIndex,
            cursor.After,
            point
        );
        d.Routes[routeIndex] = route with { Points = plan.Routes[routeIndex].ToList() };
        d = d with
        {
            Weights = RouteInsertion
                .Weights(
                    d.Weights!.Select(w => (w.From, w.To, w.Percent)),
                    plan,
                    point,
                    point < graph.Next.Length && graph.Next[point].Contains(plan.Next)
                )
                .Select(w => new SavedWeight(w.From, w.To, w.Percent))
                .ToList(),
        };
        string before = cursor.Expected;
        int after = cursor.After;
        CommitEditor(d);
        cursor.History.Add((before, after));
        if (cursor.History.Count > 32)
            cursor.History.RemoveAt(0);
        cursor.After++;
        cursor.Expected = EditorSnapshot(d);
        p.PrintToChat(
            ChatText.AdminPrefix
                + $"Inserted {(ride != null ? "attached RIDE " : attack ? "attack " : ladder ? "ladder " : "")}point #{point + 1} before #{cursor.Next + 1}. Add more or choose Finish inserting."
        );
    }

    private void RebaseInsertionsAfterDeletion(
        SavedRouteDraft before,
        SavedRouteDraft after,
        int removed,
        IReadOnlyDictionary<int, int> remap
    )
    {
        string original = EditorSnapshot(before),
            updated = EditorSnapshot(after);
        var updatedRoutes = after.Routes
            ?? throw new InvalidOperationException("Updated route list is missing.");
        var paths = updatedRoutes.Select(r => r.Points.ToArray()).ToArray();
        foreach (var pair in routeInsertions.ToArray())
        {
            var cursor = pair.Value;
            if (cursor.Expected != original)
                continue; // Retain the existing stale-edit guard for unrelated/concurrent changes.
            var previous = before.Routes!.FirstOrDefault(r => r.Id == cursor.RouteId);
            var current = updatedRoutes.FirstOrDefault(r => r.Id == cursor.RouteId);
            var rebased =
                previous != null
                    ? RouteInsertionDeletion.Rebase(previous.Points.ToArray(), cursor.After, removed, remap)
                    : null;
            if (current == null || rebased == null)
            {
                routeInsertions.Remove(pair.Key);
                continue;
            }
            cursor.History.Clear();
            cursor.After = rebased.Value.After;
            cursor.Next = rebased.Value.Next;
            cursor.Expected = updated;
            if (cursor.Next >= 0)
                continue;
            int anchor = current.Points[cursor.After];
            var candidates = RouteInsertion.Candidates(paths, anchor);
            if (candidates.Select(c => c.Next).Distinct().Count() == 1)
            {
                // A deleted merge endpoint may leave its continuation on a contracted join route.
                var match = candidates.OrderByDescending(c => paths[c.Route].Length).First();
                cursor.RouteId = updatedRoutes[match.Route].Id;
                cursor.After = match.After;
                cursor.Next = match.Next;
                editingRoutes[pair.Key] = cursor.RouteId;
            }
            else
            {
                routeInsertions.Remove(pair.Key);
                // A terminal deletion returns to append mode; ambiguous junctions keep their saved graph and need a new segment choice.
            }
        }
    }

    private void UndoInsertion(CCSPlayerController p, InsertionCursor cursor)
    {
        ReadInsertion(p, cursor);
        if (cursor.History.Count == 0)
            throw new InvalidOperationException("No insertion undo history is available.");
        var prior = cursor.History[^1];
        var d = JsonSerializer.Deserialize<SavedRouteDraft>(prior.Before, RouteJson)
            ?? throw new InvalidOperationException("Could not read insertion undo state.");
        CommitEditor(d);
        cursor.History.RemoveAt(cursor.History.Count - 1);
        cursor.After = prior.After;
        cursor.Expected = EditorSnapshot(d);
        p.PrintToChat(
            ChatText.AdminPrefix + "Undid the last inserted point. The original continuation is preserved."
        );
    }
}
