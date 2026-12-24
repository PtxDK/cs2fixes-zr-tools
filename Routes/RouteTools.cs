using System.Text.Json;
using System.Text.RegularExpressions;
using CounterStrikeSharp.API;
using CounterStrikeSharp.API.Core;
using CounterStrikeSharp.API.Modules.Utils;
using Nvm.Routes;

namespace Nvm.ZRTools;

public sealed partial class ZRTools
{
    private static readonly JsonSerializerOptions RouteJson = SavedRouteDraft.Json;
    private readonly Dictionary<ulong, string> editingRoutes = new();

    private sealed record QuickMerge(
        int Destination,
        int Point,
        long Started,
        string Before,
        string Expected
    );

    private readonly Dictionary<ulong, QuickMerge> quickMerges = new();
    private readonly HashSet<ulong> pendingRoutes = new();

    private string RouteDraftPath(string map)
    {
        if (!Regex.IsMatch(map, @"\A[A-Za-z0-9_-]+\z"))
            throw new InvalidOperationException("Unsupported map name.");
        return Path.GetFullPath(
            Path.Combine(ModuleDirectory, "../../configs/plugins/ZRTools/routes", map + ".draft.json")
        );
    }

    private static SavedRouteDraft LoadRouteDraft(string map, string path, out RouteGraph graph)
    {
        var draft = File.Exists(path)
            ? SavedRouteDraft.Parse(File.ReadAllText(path), map)
            : new SavedRouteDraft(2, map, new(), new(), new());
        graph = draft.BuildGraph();
        draft.Routes!.RemoveAll(r => r.Points.Count == 0);
        return draft;
    }

    private static SavedRouteDraft LoadRouteDraft(string map, string path) =>
        LoadRouteDraft(map, path, out _);

    private static void SaveRouteDraft(string path, SavedRouteDraft draft)
    {
        RouteDraftStorage.Save(path, JsonSerializer.Serialize(draft, RouteJson), draft.Map);
    }

    private SavedRouteDraft ReadEditor() => LoadRouteDraft(Server.MapName, RouteDraftPath(Server.MapName));

    private void CommitEditor(SavedRouteDraft d)
    {
        SaveRouteDraft(RouteDraftPath(d.Map), d);
        RefreshZombieWin(d);
        pointCycles.Clear();
        var kept = d.Routes!.Where(r => r.Points.Count > 0).Select(r => r.Id).ToHashSet();
        foreach (var id in editingRoutes.Where(e => !kept.Contains(e.Value)).Select(e => e.Key).ToArray())
            editingRoutes.Remove(id);
        RouteToolsChanged();
    }

    private SavedRoute? ActiveRoute(CCSPlayerController p, SavedRouteDraft d)
    {
        if (pendingRoutes.Contains(p.SteamID))
            return null;
        if (editingRoutes.TryGetValue(p.SteamID, out string? id))
            return d.Routes!.FirstOrDefault(r => r.Id == id);
        return null;
    }

    private Vector AimFloor(CCSPlayerController p) => AimFloor(GetRouteAimView(p));

    private Vector AimFloor(RouteAimView view)
    {
        var hit = Trace.TraceShape(view.Eye, view.Angles, view.Pawn, placementCollision);
        if (!hit.DidHit() || hit.IsAllSolid || TraceEntity(hit) == "player")
            throw new InvalidOperationException("Aim at a solid map surface near the point.");
        return new(hit.EndPos.X, hit.EndPos.Y, hit.EndPos.Z + 2);
    }

    private static int NearPoint(SavedRouteDraft d, Vector at, float radius, ISet<int>? preferred = null)
    {
        int result = -1;
        double best = radius * radius;
        for (int i = 0; i < d.Points.Count; i++)
        {
            var p = d.Points[i];
            double distance = Math.Pow(p.X - at.X, 2) + Math.Pow(p.Y - at.Y, 2) + Math.Pow(p.Z - at.Z, 2);
            if (p.Attack is { } attack)
                distance = Math.Min(
                    distance,
                    Math.Pow(attack.X - at.X, 2) + Math.Pow(attack.Y - at.Y, 2) + Math.Pow(attack.Z - at.Z, 2)
                );
            if (
                distance < best
                || result >= 0
                    && Math.Abs(distance - best) < .001
                    && preferred != null
                    && preferred.Contains(i)
                    && !preferred.Contains(result)
            )
            {
                best = distance;
                result = i;
            }
        }
        return result;
    }

    private void EditSafe(CCSPlayerController p, Action action)
    {
        if (!CanManage(p))
            return;
        try
        {
            action();
        }
        catch (Exception e)
        {
            Console.WriteLine("[ZRTools] Route editor: " + e.Message);
            p.PrintToChat(ChatText.AdminError(e.Message));
        }
    }

    private void StartRoute(CCSPlayerController p, bool branch) => EditSafe(p, () =>
        {
            ResetCycle(p.SteamID);
            var d = ReadEditor();
            int start = branch ? NearPoint(d, AimFloor(p), 64) : -1;
            if (branch && start < 0)
                throw new InvalidOperationException("Aim within 64 units of an existing point.");
            if (d.Routes!.Count >= 1024)
                throw new InvalidOperationException("Maximum route count reached.");
            if (!branch)
            {
                routeInsertions.Remove(p.SteamID);
                pendingRoutes.Add(p.SteamID);
                editingRoutes.Remove(p.SteamID);
                p.PrintToChat(
                    ChatText.AdminPrefix
                        + "New route selected. It will be saved when you place its first point."
                );
                return;
            }
            string id = "route-" + Guid.NewGuid().ToString("N")[..8];
            d.Routes.Add(new(id, new() { start }));
            CommitEditor(d);
            routeInsertions.Remove(p.SteamID);
            pendingRoutes.Remove(p.SteamID);
            editingRoutes[p.SteamID] = id;
            p.PrintToChat(
                ChatText.AdminPrefix
                    + $"Started {id}"
                    + (
                        start < 0
                            ? ". Place its first point."
                            : $" from point #{start + 1}. Place its next point."
                    )
            );
        });

    private void SetCrouchPoint(CCSPlayerController p, SavedRouteDraft d, int node)
    {
        var view = GetRouteAimView(p);
        var saved = d.Points[node];
        FitRoutePoint(view, new Vector(saved.X, saved.Y, saved.Z), true);
        string before = EditorSnapshot(d);
        d.Points[node] = saved with { Movement = "crouch", LadderYaw = null, Attack = null };
        CommitEditor(d);
        foreach (var cursor in routeInsertions.Values.Where(c => c.Expected == before))
        {
            cursor.Expected = EditorSnapshot(d);
            cursor.History.Clear();
        }
        p.PrintToChat(ChatText.AdminPrefix + $"Point #{node + 1}: CROUCH.");
    }

    private void SelectAimedRoute(CCSPlayerController p, string id, string snapshot)
    {
        var d = CheckedEditor(snapshot);
        if (!d.Routes!.Any(r => r.Id == id))
            throw new InvalidOperationException("Route no longer exists.");
        routeInsertions.Remove(p.SteamID);
        pendingRoutes.Remove(p.SteamID);
        editingRoutes[p.SteamID] = id;
        p.PrintToChat(ChatText.AdminPrefix + $"Selected {id}. Your next point command uses this route.");
    }

    private static bool HasMergedContinuation(SavedRouteDraft draft, SavedRoute path) =>
        path.Closed
        && path.Points.Count > 0
        && RouteInsertion.ClosedWithExit(path.Closed, path.Points[^1], draft.Routes!.Select(r => r.Points));

    // A repeated click can cancel a just-created merge. Resolve it before selecting a path.
    private void SelectCycleOrMerge(CCSPlayerController p, SavedRouteDraft draft, int aimed)
    {
        var paths = draft.Routes!;
        int current = editingRoutes.TryGetValue(p.SteamID, out var id)
            ? paths.FindIndex(r => r.Id == id)
            : -1;
        bool cancelled = false;
        if (quickMerges.Remove(p.SteamID, out var recent) && current < 0 && recent.Point == aimed)
        {
            long elapsed = Environment.TickCount64 - recent.Started;
            if (elapsed <= RouteInsertion.MergeWindowMs)
            {
                if (
                    !RouteInsertion.CanCancel(
                        elapsed,
                        aimed,
                        recent.Point,
                        EditorSnapshot(draft),
                        recent.Expected
                    )
                )
                    throw new InvalidOperationException(
                        "Routes changed since the merge. Nothing was overwritten."
                    );
                draft = JsonSerializer.Deserialize<SavedRouteDraft>(recent.Before, RouteJson)!;
                CommitEditor(draft);
                paths = draft.Routes!;
                current = recent.Destination;
                cancelled = true;
            }
        }
        var pick = RouteInsertion.PickAnchor(paths.Select(r => r.Points.ToArray()).ToArray(), current, aimed);
        if (pick.Route < 0)
            throw new InvalidOperationException("Point has no route.");
        if (
            !cancelled
            && !detachedStarts.ContainsKey(KeyOf(draft.Points[aimed]))
            && current >= 0
            && RouteInsertion.ShouldMerge(
                current,
                pick.Route,
                HasMergedContinuation(draft, paths[current]),
                routeInsertions.ContainsKey(p.SteamID),
                paths[current].Points.Count
            )
            && !RouteInsertion.WouldLoop(draft.BuildGraph().Next, paths[current].Points[^1], aimed)
        )
        {
            var source = paths[current];
            string before = EditorSnapshot(draft);
            draft.Weights!.RemoveAll(w => w.From == source.Points[^1]);
            source.Points.Add(aimed);
            paths[current] = source with { Closed = true };
            CommitEditor(draft);
            // Keep only the short-lived cancel snapshot. A completed path is no longer an insertion cursor.
            editingRoutes.Remove(p.SteamID);
            routeInsertions.Remove(p.SteamID);
            routeMarkersDirty = true;
            quickMerges[p.SteamID] = new(
                pick.Route,
                aimed,
                Environment.TickCount64,
                before,
                EditorSnapshot(draft)
            );
            p.PrintToChat(
                ChatText.AdminPrefix
                    + $"Merged into {paths[pick.Route].Id} at #{aimed + 1}. Click again within 3s to cancel. Empty ground starts a separate route."
            );
            return;
        }
        var path = paths[pick.Route];
        var last = path.Points.Count - 1;
        int active = last;
        if (routeInsertions.TryGetValue(p.SteamID, out var prior))
            active = prior.RouteId == path.Id && prior.Expected == EditorSnapshot(draft) ? prior.After : -1;
        if (
            !cancelled
            && current == pick.Route
            && active >= 0
            && active <= last
            && path.Points[active] == aimed
        )
        {
            CycleWaypoint(p, draft, aimed);
            return;
        }
        ResetCycle(p.SteamID);
        editingRoutes[p.SteamID] = path.Id;
        routeInsertions.Remove(p.SteamID);
        if (pick.After < last)
            routeInsertions[p.SteamID] = new()
            {
                Quick = true,
                RouteId = path.Id,
                After = pick.After,
                Next = path.Points[pick.After + 1],
                Expected = EditorSnapshot(draft),
            };
        string mode =
            pick.After < last ? $"Insert before #{path.Points[pick.After + 1] + 1}."
            : HasMergedContinuation(draft, path) ? "Next placement inserts along the continuation."
            : "Append here.";
        p.PrintToChat(
            ChatText.AdminPrefix
                + (cancelled ? "Merge cancelled. " : "")
                + $"Selected #{aimed + 1} on {path.Id}. {mode} Click again to cycle type."
        );
        return;
    }

    private void AddRoutePoint(
        CCSPlayerController p,
        bool ladder = false,
        bool attack = false,
        bool crouch = false,
        bool quick = false
    ) => EditSafe(p, () =>
        {
            if (quick)
            {
                var steps = CtSteps().ToList();
                int marker = steps.Count == 0 ? -1 : CtPick(GetRouteAimView(p), steps);
                if (marker >= 0)
                {
                    steps.RemoveAt(marker);
                    SaveCt(p, steps, $"Removed CT #{marker + 1}. Following steps renumbered.");
                    return;
                }
            }
            var d = ReadEditor();
            PointCycle? action = null;
            if (
                quick
                && pointCycles.TryGetValue(p.SteamID, out var cycle)
                && WaypointCycle.StartsBranch(cycle.State)
            )
            {
                if (EditorSnapshot(d) != cycle.Expected)
                {
                    ResetCycle(p.SteamID);
                    throw new InvalidOperationException("Routes changed. Select the starting point again.");
                }
                if (AimedSavedRoutePoint(p, d) == cycle.Point)
                {
                    CycleWaypoint(p, d, cycle.Point);
                    return;
                }
                action = cycle;
            }
            if (action == null && quick && !pendingRoutes.Contains(p.SteamID))
            {
                int aimed = AimedSavedRoutePoint(p, d);
                if (aimed >= 0)
                {
                    SelectCycleOrMerge(p, d, aimed);
                    return;
                }
            }
            if (
                action == null
                && !ladder
                && !attack
                && !crouch
                && editingRoutes.TryGetValue(p.SteamID, out var selectedId)
            )
            {
                var selectedRoute = d.Routes!.FirstOrDefault(r => r.Id == selectedId);
                int aimed = AimedSavedRoutePoint(p, d);
                if (aimed >= 0 && selectedRoute != null && selectedRoute.Points.Contains(aimed))
                {
                    CycleWaypoint(p, d, aimed);
                    return;
                }
            }
            if (quick)
                quickMerges.Remove(p.SteamID);
            if (action == null && routeInsertions.TryGetValue(p.SteamID, out var insertion))
            {
                AddInsertionPoint(p, insertion, ladder, attack, crouch);
                return;
            }
            if (
                action == null
                && !ladder
                && !attack
                && !crouch
                && !pendingRoutes.Contains(p.SteamID)
                && !editingRoutes.ContainsKey(p.SteamID)
                && d.Routes!.Count > 0
            )
            {
                int aimed = NearPoint(d, AimFloor(p), 32);
                if (aimed >= 0)
                {
                    var matches = d.Routes.Where(r => r.Points.Contains(aimed)).ToArray();
                    if (matches.Length == 1)
                    {
                        SelectAimedRoute(p, matches[0].Id, EditorSnapshot(d));
                        return;
                    }
                    if (matches.Length > 1)
                    {
                        if (api == null)
                            throw new InvalidOperationException(
                                "This point belongs to several routes. Select one in the route editor."
                            );
                        string snapshot = EditorSnapshot(d);
                        var menu = api.CreateMenuWithBack($"Point #{aimed + 1}: select route", "zr_tools", p);
                        foreach (var match in matches)
                        {
                            string id = match.Id;
                            api.AddMenuOption(menu, id, a =>
                                EditSafe(a, () => SelectAimedRoute(a, id, snapshot))
                            );
                        }
                        api.OpenMenu(menu, p);
                        return;
                    }
                }
            }
            var route = ActiveRoute(p, d);
            if (action != null)
            {
                if (d.Routes!.Count >= 1024)
                    throw new InvalidOperationException("Maximum route count reached.");
                route = new("route-" + Guid.NewGuid().ToString("N")[..8], new() { action.Point });
                d.Routes.Add(route);
            }
            // Empty-ground quick placement shares Start separate route's first-point transaction.
            if (route == null && (quick || pendingRoutes.Contains(p.SteamID) || d.Routes!.Count == 0))
            {
                if (d.Routes!.Count >= 1024)
                    throw new InvalidOperationException("Maximum route count reached.");
                string id = d.Routes.Count == 0 ? "main" : "route-" + Guid.NewGuid().ToString("N")[..8];
                route = new(id, new());
                d.Routes.Add(route);
            }
            if (route == null)
                throw new InvalidOperationException("Select or start a route in the route editor.");
            if (HasMergedContinuation(d, route))
            {
                var paths = d.Routes!;
                var exits = RouteInsertion.Continuations(
                    paths.Select(r => r.Points.ToArray()).ToArray(),
                    route.Points[^1]
                );
                string snapshot = EditorSnapshot(d);
                if (exits.Length != 1)
                {
                    if (api == null || exits.Length == 0)
                        throw new InvalidOperationException(
                            "Choose the outgoing segment in the route editor."
                        );
                    var menu = api.CreateMenuWithBack(
                        $"Point #{route.Points[^1] + 1}: insert before",
                        "zr_tools",
                        p
                    );
                    foreach (var exit in exits)
                    {
                        string id = paths[exit.Route].Id;
                        api.AddMenuOption(menu, $"Point #{exit.Next + 1} ({id})", a =>
                            EditSafe(a, () => BeginInsertion(a, id, exit.After, snapshot))
                        );
                    }
                    api.OpenMenu(menu, p);
                    return;
                }
                var match = exits[0];
                var cursor = new InsertionCursor
                {
                    RouteId = paths[match.Route].Id,
                    After = match.After,
                    Next = match.Next,
                    Expected = snapshot,
                };
                AddInsertionPoint(p, cursor, ladder, attack, crouch);
                if (cursor.History.Count > 0)
                {
                    editingRoutes[p.SteamID] = cursor.RouteId;
                    routeInsertions[p.SteamID] = cursor;
                    quickMerges.Remove(p.SteamID);
                    routeMarkersDirty = true;
                }
                return;
            }
            var view = GetRouteAimView(p);
            var (picked, attackPick) = PickRouteInteraction(view, ladder, attack, crouch);
            attack = attackPick != null;
            WarnRaisedAttack(p, attackPick);
            ladder = picked != null;
            var at = attackPick?.Stand ?? picked?.Position ?? AimFloor(view);
            int existing = NearPoint(d, at, 32, route.Points.ToHashSet());
            bool explicitCrouch = crouch;
            if (existing < 0 && !ladder && !attack)
            {
                at = FitRouteMovement(view, at, ref crouch);
                existing = NearPoint(d, at, 32, route.Points.ToHashSet());
            }
            if (route.Points.Count == 0 && existing >= 0)
                throw new InvalidOperationException("Aim at empty ground to start a separate route.");
            if (action != null && existing >= 0)
                throw new InvalidOperationException(
                    "Place the first new waypoint away from existing markers."
                );
            if (explicitCrouch && existing >= 0)
            {
                SetCrouchPoint(p, d, existing);
                return;
            }
            if (ladder && existing >= 0)
            {
                SetLadderPoint(p, d, existing, picked!.Yaw);
                return;
            }
            if (attack && existing >= 0)
            {
                SetAttackPoint(p, d, existing, attackPick!.Target);
                return;
            }
            if (!ladder && route.Points.Count > 0 && existing == route.Points[^1])
            {
                CycleWaypoint(p, d, existing);
                return;
            }
            if (route.Closed)
            {
                int index = d.Routes!.IndexOf(route);
                route = route with { Closed = false };
                d.Routes[index] = route;
            }
            if (route.Points.Count > 0 && existing == route.Points[^1])
                throw new InvalidOperationException("That is already this route's last point.");
            int previous = route.Points.Count > 0 ? route.Points[^1] : -1;
            if (
                existing >= 0
                && previous >= 0
                && (
                    route.Points.Contains(existing)
                    || RouteInsertion.WouldLoop(d.BuildGraph().Next, previous, existing)
                )
            )
                throw new InvalidOperationException(
                    "That link would loop back to an earlier point. Aim directly at its marker to select it."
                );
            if (existing >= 0)
            {
                route.Points.Add(existing);
                int index = d.Routes!.IndexOf(route);
                d.Routes[index] = route with { Closed = true };
            }
            else
            {
                if (d.Points.Count >= 4096)
                    throw new InvalidOperationException("Maximum point count reached.");
                existing = d.Points.Count;
                d.Points.Add(
                    new(
                        at.X,
                        at.Y,
                        at.Z,
                        view.Angles.Y,
                        p.SteamID,
                        DateTime.UtcNow,
                        attack ? "attack"
                            : ladder ? "ladder"
                            : crouch ? "crouch"
                            : "walk",
                        picked?.Yaw,
                        attackPick?.Target
                    )
                );
                route.Points.Add(existing);
            }
            if (previous >= 0)
                d.Weights!.RemoveAll(w => w.From == previous);
            CommitEditor(d);
            if (action != null)
            {
                routeInsertions.Remove(p.SteamID);
                quickMerges.Remove(p.SteamID);
            }
            pendingRoutes.Remove(p.SteamID);
            quickMerges.Remove(p.SteamID);
            if (d.Routes!.First(r => r.Id == route.Id).Closed)
            {
                editingRoutes.Remove(p.SteamID);
                routeInsertions.Remove(p.SteamID);
                routeMarkersDirty = true;
            }
            else
                editingRoutes[p.SteamID] = route.Id;
            p.PrintToChat(
                ChatText.AdminPrefix
                    + $"Saved {(attack ? "attack " : ladder ? "ladder " : "")}point #{existing + 1} on {route.Id}."
                    + (
                        d.Routes!.First(r => r.Id == route.Id).Closed
                            ? " Merged into existing point; route finished."
                            : ""
                    )
            );
        });

    private void UndoRoutePoint(CCSPlayerController p) => EditSafe(p, () =>
        {
            if (routeInsertions.TryGetValue(p.SteamID, out var insertion))
            {
                UndoInsertion(p, insertion);
                return;
            }
            var d = ReadEditor();
            var route = ActiveRoute(p, d) ?? throw new InvalidOperationException("Select a route first.");
            if (route.Points.Count == 0)
                throw new InvalidOperationException("This route is empty.");
            int previous = route.Points.Count > 1 ? route.Points[^2] : -1;
            route.Points.RemoveAt(route.Points.Count - 1);
            d.Routes![d.Routes.IndexOf(route)] = route with { Closed = false };
            d.Weights!.RemoveAll(w => w.From == previous);
            var used = d.Routes.SelectMany(r => r.Points).Distinct().OrderBy(i => i).ToArray();
            var remap = used.Select((old, index) => (old, index)).ToDictionary(i => i.old, i => i.index);
            var compact = d with
            {
                Points = used.Select(i => d.Points[i]).ToList(),
                Routes = d
                    .Routes.Select(r => r with { Points = r.Points.Select(i => remap[i]).ToList() })
                    .ToList(),
                Weights = d
                    .Weights.Where(w => remap.ContainsKey(w.From) && remap.ContainsKey(w.To))
                    .Select(w => new SavedWeight(remap[w.From], remap[w.To], w.Percent))
                    .ToList(),
            };
            CommitEditor(compact);
            p.PrintToChat(
                ChatText.AdminPrefix + "Removed this route's last point. Shared points are preserved."
            );
        });

    private void DeleteOrEditCt(CCSPlayerController p) => EditSafe(p, () =>
        {
            var view = GetRouteAimView(p);
            bool button = CtButton(view) != null;
            bool ct = CtPick(view, CtSteps()) >= 0;
            if (CtStep.UseCtEditor(button, ct, AimedSavedRoutePoint(p, ReadEditor()) >= 0))
            {
                EditCt(p, "cycle");
                return;
            }
            DeleteRoutePoint(p);
        });

    private void DeleteRoutePoint(CCSPlayerController p) => EditSafe(p, () =>
        {
            var d = ReadEditor();
            int node = AimedSavedRoutePoint(p, d);
            if (node < 0)
                throw new InvalidOperationException(
                    "Aim at a zombie marker to delete it. Use css_zr_zombie_waypoint to delete a CT marker."
                );
            var graph = d.BuildGraph();
            var plan = RouteDeletion.Plan(
                graph,
                d.Routes!.Select(r => r.Points.ToArray()).ToArray(),
                node,
                d.Routes!.Select(r => r.Closed).ToArray()
            );
            var remap = plan
                .KeptPoints.Select((old, index) => (old, index))
                .ToDictionary(i => i.old, i => i.index);
            var routes = d.Routes!.Select(
                    (route, index) => route with { Points = plan.Routes[index].ToList() }
                )
                .Where(route => route.Points.Count > 0)
                .ToList();
            foreach (var connection in plan.Connections)
                routes.Add(new("join-" + Guid.NewGuid().ToString("N")[..8], connection.ToList(), true));
            var updated = d with
            {
                Points = plan.KeptPoints.Select(i => d.Points[i]).ToList(),
                Routes = routes,
                Weights = d.Weights!.Where(w =>
                        w.From != node && w.To != node && !plan.ChangedSources.Contains(w.From)
                    )
                    .Select(w => new SavedWeight(remap[w.From], remap[w.To], w.Percent))
                    .ToList(),
            };
            // Deleting an actual terminal endpoint reopens the route for appending.
            var updatedGraph = updated.BuildGraph();
            var originalRoutes = d.Routes!.ToDictionary(route => route.Id);
            updated = updated with
            {
                Routes = updated
                    .Routes!.Select(route =>
                        route.Points.Count > 0
                        && originalRoutes.TryGetValue(route.Id, out var prior)
                        && RouteInsertionDeletion.ShouldReopen(
                            route.Closed,
                            prior.Points[^1],
                            node,
                            updatedGraph.Next[route.Points[^1]].Length
                        )
                            ? route with
                            {
                                Closed = false,
                            }
                            : route
                    )
                    .ToList(),
            };
            bool wasInserting = routeInsertions.ContainsKey(p.SteamID);
            CommitEditor(updated);
            RebaseInsertionsAfterDeletion(d, updated, node, remap);
            string continuation = wasInserting
                ? (
                    routeInsertions.TryGetValue(p.SteamID, out var cursor)
                        ? $" Insertion continues before point #{cursor.Next + 1}."
                        : " Insertion ended; append normally at an open end, or choose Insert after a point to select a junction continuation."
                )
                : "";
            p.PrintToChat(
                ChatText.AdminPrefix
                    + $"Deleted point #{node + 1}. {updated.Points.Count} points remain."
                    + continuation
            );
        });

    private void DeleteRoutePointAndConnections(CCSPlayerController p) => EditSafe(p, () =>
        {
            var d = ReadEditor();
            int node = AimedSavedRoutePoint(p, d);
            if (node < 0)
                throw new InvalidOperationException("Aim at a saved route point.");
            var graph = d.BuildGraph();
            var plan = RouteDeletion.Disconnect(
                graph,
                d.Routes!.Select(r => r.Points.ToArray()).ToArray(),
                node
            );
            var remap = plan
                .KeptPoints.Select((old, index) => (old, index))
                .ToDictionary(pair => pair.old, pair => pair.index);
            var used = new HashSet<int>();
            var paths = plan
                .Segments.Select(segment =>
                {
                    var old = d.Routes![segment.SourceRoute];
                    return new SavedRoute(
                        used.Add(segment.SourceRoute)
                            ? old.Id
                            : old.Id + "-cut-" + Guid.NewGuid().ToString("N")[..8],
                        segment.Points.ToList(),
                        old.Closed && segment.KeepsOriginalEnd
                    );
                })
                .ToList();
            var updated = d with
            {
                Points = plan.KeptPoints.Select(i => d.Points[i]).ToList(),
                Routes = paths,
                Weights = d.Weights!.Where(w =>
                        w.From != node && w.To != node && !plan.ChangedSources.Contains(w.From)
                    )
                    .Select(w => new SavedWeight(remap[w.From], remap[w.To], w.Percent))
                    .ToList(),
            };
            CommitEditor(updated);
            routeInsertions.Clear();
            p.PrintToChat(
                ChatText.AdminPrefix
                    + $"Deleted point #{node + 1} and every connection through it. Remaining path sections stay separate; insertion mode ended."
            );
        });

    private void RegisterRoutePointCommands()
    {
        foreach (string cmd in new[] { "css_zrwin", "css_zr_zombie_win" })
            AddCommand(cmd, "Toggle WIN on the aimed zombie waypoint", (p, c) =>
            {
                if (p != null)
                    ToggleZombieWin(p);
            });
        RegisterAttackPointCommands();
        foreach (string command in new[] { "css_zr_route_delete_all", "css_zrroutedeleteall" })
            AddCommand(
                command,
                "Delete the aimed point and all connections without reconnecting paths",
                (p, c) =>
                {
                    if (p != null)
                        DeleteRoutePointAndConnections(p);
                }
            );
        foreach (string command in new[] { "css_zr_route_crouch", "css_zrroutecrouch" })
            AddCommand(command, "Place a crouch point or convert the aimed point", (p, c) =>
            {
                if (p != null)
                    AddRoutePoint(p, crouch: true);
            });
        foreach (string command in new[] { "css_zr_route_jump", "css_zrroutejump" })
            AddCommand(
                command,
                "Cycle the aimed point: normal / jump / slow / wait / stack / ride / crouch / lock / try / branch / new route",
                (p, c) =>
                {
                    if (p != null)
                        CycleAimedWaypoint(p);
                }
            );
        AddCommand("css_zr_route_ladder", "Add a ladder climb point at the crosshair", (p, c) =>
        {
            if (p != null)
                AddRoutePoint(p, true);
        });
        AddCommand("css_zrrouteladder", "Add a ladder climb point at the crosshair", (p, c) =>
        {
            if (p != null)
                AddRoutePoint(p, true);
        });
        RegisterLadderSurfaceProbe();
        AddCommand("css_zr_route_probe_at", "Read-only placement replay at coordinates", PlacementProbeAt);
        AddCommand("css_zr_route_probe", "Read-only placement trace diagnostics", PlacementProbe);
        AddCommand("css_zrrouteprobe", "Read-only placement trace diagnostics", PlacementProbe);
        RegisterListener<Listeners.OnMapStart>(_ =>
        {
            detachedStarts.Clear();
            pointCycles.Clear();
            editingRoutes.Clear();
            pendingRoutes.Clear();
            routeInsertions.Clear();
            quickMerges.Clear();
        });
        RegisterListener<Listeners.OnClientDisconnectPost>(slot =>
        {
            var p = Utilities.GetPlayerFromSlot(slot);
            if (p != null)
            {
                ResetCycle(p.SteamID);
                quickMerges.Remove(p.SteamID);
                editingRoutes.Remove(p.SteamID);
                pendingRoutes.Remove(p.SteamID);
                routeInsertions.Remove(p.SteamID);
            }
        });
        AddCommand(
            "css_zr_route_insert",
            "Insert points after the aimed point on the selected route",
            (p, c) =>
            {
                if (p != null)
                    StartInsertion(p);
            }
        );
        AddCommand("css_zrrouteinsert", "Insert points after the aimed point on the selected route", (p, c) =>
        {
            if (p != null)
                StartInsertion(p);
        });
        AddCommand("css_zr_route_insert_stop", "Finish inserting points", (p, c) =>
        {
            if (p != null)
                FinishInsertion(p);
        });
        AddCommand("css_zrrouteinsertstop", "Finish inserting points", (p, c) =>
        {
            if (p != null)
                FinishInsertion(p);
        });
        AddCommand(
            "css_zr_human_waypoint",
            "Cycle CT marker, delete zombie point or place CT marker on empty ground",
            (p, c) =>
            {
                if (p != null)
                    DeleteOrEditCt(p);
            }
        );
        AddCommand(
            "css_zrhumanwaypoint",
            "Cycle CT marker, delete zombie point or place CT marker on empty ground",
            (p, c) =>
            {
                if (p != null)
                    DeleteOrEditCt(p);
            }
        );
        AddCommand(
            "css_zr_zombie_waypoint",
            "Delete aimed CT marker or select, cycle, place or merge a zombie point. Repeat on the merge within 3s to cancel and switch routes.",
            (p, c) =>
            {
                if (p != null)
                    AddRoutePoint(p, quick: true);
            }
        );
        AddCommand(
            "css_zrzombiewaypoint",
            "Delete aimed CT marker or select, cycle, place or merge a zombie point. Repeat on the merge within 3s to cancel and switch routes.",
            (p, c) =>
            {
                if (p != null)
                    AddRoutePoint(p, quick: true);
            }
        );
        AddCommand("css_zr_route_undo", "Undo the selected route's last point", (p, c) =>
        {
            if (p != null)
                UndoRoutePoint(p);
        });
        AddCommand("css_zrrouteundo", "Undo the selected route's last point", (p, c) =>
        {
            if (p != null)
                UndoRoutePoint(p);
        });
        AddCommand("css_zr_route_new", "Start a separate route", (p, c) =>
        {
            if (p != null)
                StartRoute(p, false);
        });
        AddCommand("css_zrroutenew", "Start a separate route", (p, c) =>
        {
            if (p != null)
                StartRoute(p, false);
        });
        AddCommand("css_zr_route_branch", "Start a branch at the aimed point", (p, c) =>
        {
            if (p != null)
                StartRoute(p, true);
        });
        AddCommand("css_zrroutebranch", "Start a branch at the aimed point", (p, c) =>
        {
            if (p != null)
                StartRoute(p, true);
        });
    }

    private object RouteEditorMenu(CCSPlayerController p)
    {
        var menu = api!.CreateMenuWithBack("Zombie Route Editor", "zr_tools", p);
        api.AddMenuOption(menu, "Toggle WIN on aimed zombie waypoint", ToggleZombieWin);
        api.AddMenuOption(menu, "Activate route...", a =>
            EditSafe(a, () => api.OpenMenu(ActivateRouteMenu(a), a))
        );
        api.AddMenuOption(menu, "Place / cycle zombie waypoint", a =>
        {
            AddRoutePoint(a, quick: true);
            api.OpenMenu(RouteEditorMenu(a), a);
        });
        try
        {
            var d = ReadEditor();
            var active = ActiveRoute(p, d);
            api.AddMenuOption(
                menu,
                $"Editing: {active?.Id ?? (pendingRoutes.Contains(p.SteamID) ? "new (first point pending)" : "none")}{(routeInsertions.ContainsKey(p.SteamID) ? " [INSERT]" : "")}; {d.Routes!.Count} routes / {d.Points.Count} points",
                _ => { },
                true
            );
            if (routeViewers.Contains(p.SteamID))
                api.AddMenuOption(
                    menu,
                    "Zombies: light red (brighter when selected) | CT: blue",
                    _ => { },
                    true
                );
            api.AddMenuOption(menu, "Insert points after aimed point", StartInsertion);
            if (routeInsertions.ContainsKey(p.SteamID))
                api.AddMenuOption(menu, "Finish inserting (return to append)", a =>
                {
                    FinishInsertion(a);
                    api.OpenMenu(RouteEditorMenu(a), a);
                });
            api.AddMenuOption(menu, "Delete aimed point (reconnect path)", a =>
            {
                DeleteRoutePoint(a);
                api.OpenMenu(RouteEditorMenu(a), a);
            });
            api.AddMenuOption(menu, "Delete aimed point + all connections", a =>
            {
                DeleteRoutePointAndConnections(a);
                api.OpenMenu(RouteEditorMenu(a), a);
            });
            api.AddMenuOption(menu, "Start branch from aimed point", a =>
            {
                StartRoute(a, true);
                api.OpenMenu(RouteEditorMenu(a), a);
            });
            api.AddMenuOption(menu, "Start separate route", a =>
            {
                StartRoute(a, false);
                api.OpenMenu(RouteEditorMenu(a), a);
            });
            api.AddMenuOption(menu, "Undo selected route's last point", a =>
            {
                UndoRoutePoint(a);
                api.OpenMenu(RouteEditorMenu(a), a);
            });
            api.AddMenuOption(menu, "Edit aimed junction percentages", a =>
                EditSafe(a, () =>
                {
                    var current = ReadEditor();
                    int node = AimedSavedRoutePoint(a, current);
                    if (node < 0)
                        throw new InvalidOperationException("Aim at a junction point.");
                    api.OpenMenu(JunctionMenu(a, node), a);
                })
            );
        }
        catch (Exception e)
        {
            api.AddMenuOption(menu, e.Message, _ => { }, true);
        }
        return menu;
    }

    private object ActivateRouteMenu(CCSPlayerController p)
    {
        var menu = api!.CreateMenuWithBack("Activate route", "zr_tools", p);
        var d = ReadEditor();
        string snapshot = JsonSerializer.Serialize(d, RouteJson);
        foreach (var route in d.Routes!)
        {
            string id = route.Id;
            api.AddMenuOption(
                menu,
                $"{id} ({route.Points.Count} points)" + (HasMergedContinuation(d, route) ? " [merged]" : ""),
                a => EditSafe(a, () =>
                    {
                        CheckedEditor(snapshot);
                        ResetCycle(a.SteamID);
                        routeInsertions.Remove(a.SteamID);
                        pendingRoutes.Remove(a.SteamID);
                        quickMerges.Remove(a.SteamID);
                        editingRoutes[a.SteamID] = id;
                        api.OpenMenu(RouteEditorMenu(a), a);
                    })
            );
        }
        api.AddMenuOption(menu, "Back to Zombie Route Editor", a =>
        {
            if (CanManage(a))
                api.OpenMenu(RouteEditorMenu(a), a);
        });
        return menu;
    }

    private SavedRouteDraft CheckedEditor(string snapshot)
    {
        var current = ReadEditor();
        if (JsonSerializer.Serialize(current, RouteJson) != snapshot)
            throw new InvalidOperationException("Routes changed; reopen the route editor.");
        return current;
    }

    private object JunctionMenu(CCSPlayerController admin, int node)
    {
        var menu = api!.CreateMenuWithBack($"Junction #{node + 1} percentages", "zr_tools", admin);
        var d = ReadEditor();
        string snapshot = JsonSerializer.Serialize(d, RouteJson);
        var graph = d.BuildGraph();
        if (node < 0 || node >= graph.Points.Length)
        {
            api.AddMenuOption(menu, "This point no longer exists", _ => { }, true);
            return menu;
        }
        if (graph.Next[node].Length < 2)
        {
            api.AddMenuOption(menu, "This point has fewer than two outgoing directions", _ => { }, true);
            return menu;
        }
        for (int i = 0; i < graph.Next[node].Length; i++)
        {
            int target = graph.Next[node][i];
            double value = graph.Percent[node][i];
            api.AddMenuOption(menu, $"To point #{target + 1}: {value:0.##}%", p =>
                EditSafe(p, () =>
                {
                    CheckedEditor(snapshot);
                    api.OpenMenu(WeightMenu(p, node, target), p);
                })
            );
        }
        api.AddMenuOption(menu, "Reset to equal percentages", p =>
            EditSafe(p, () =>
            {
                var current = CheckedEditor(snapshot);
                current.Weights!.RemoveAll(w => w.From == node);
                CommitEditor(current);
                api.OpenMenu(JunctionMenu(p, node), p);
            })
        );
        return menu;
    }

    private object WeightMenu(CCSPlayerController admin, int node, int target)
    {
        var d = ReadEditor();
        string snapshot = JsonSerializer.Serialize(d, RouteJson);
        var graph = d.BuildGraph();
        int selected = node >= 0 && node < graph.Next.Length ? Array.IndexOf(graph.Next[node], target) : -1;
        var menu = api!.CreateMenuWithBack($"Junction #{node + 1} -> #{target + 1}", "zr_tools", admin);
        if (selected < 0 || graph.Next[node].Length < 2)
        {
            api.AddMenuOption(menu, "This junction changed; reopen the editor", _ => { }, true);
            return menu;
        }
        double current = graph.Percent[node][selected];
        api.AddMenuOption(menu, $"Current: {current:0.##}%", _ => { }, true);
        foreach (
            double percentage in new[]
            {
                Math.Round(current) - 5,
                Math.Round(current) - 1,
                Math.Round(current) + 1,
                Math.Round(current) + 5,
                1d,
                5,
                10,
                25,
                50,
                75,
                90,
                95,
                99,
            }
                .Distinct()
                .Where(v => v >= 1 && v <= 101 - graph.Next[node].Length)
        )
        {
            double value = percentage;
            api.AddMenuOption(menu, $"Set {value:0}%", p =>
                EditSafe(p, () =>
                {
                    var latest = CheckedEditor(snapshot);
                    var g = latest.BuildGraph();
                    if (node >= g.Next.Length)
                        throw new InvalidOperationException("Junction changed; reopen editor.");
                    int index = Array.IndexOf(g.Next[node], target);
                    var weights = GraphCursor.Redistribute(g.Percent[node], index, value);
                    latest.Weights!.RemoveAll(w => w.From == node);
                    for (int i = 0; i < weights.Length; i++)
                        latest.Weights.Add(new(node, g.Next[node][i], weights[i]));
                    CommitEditor(latest);
                    api.OpenMenu(JunctionMenu(p, node), p);
                })
            );
        }
        return menu;
    }
}
