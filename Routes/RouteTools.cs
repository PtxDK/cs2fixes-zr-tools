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

    private void CommitEditor(SavedRouteDraft draft)
    {
        // An edit can renumber points or change the exits on another route.
        for (int i = 0; i < draft.Points.Count; i++)
            if (draft.Points[i].Quality != null)
                draft.Points[i] = draft.Points[i] with { Quality = null };
        SaveRouteDraft(RouteDraftPath(draft.Map), draft);
        RefreshZombieWin(draft);
        pointCycles.Clear();
        var kept = draft.Routes!.Where(r => r.Points.Count > 0).Select(r => r.Id).ToHashSet();
        foreach (var id in editingRoutes.Where(e => !kept.Contains(e.Value)).Select(e => e.Key).ToArray())
            editingRoutes.Remove(id);
        RouteToolsChanged();
    }

    private SavedRoute? ActiveRoute(CCSPlayerController player, SavedRouteDraft draft)
    {
        if (pendingRoutes.Contains(player.SteamID))
            return null;
        if (editingRoutes.TryGetValue(player.SteamID, out string? id))
            return draft.Routes!.FirstOrDefault(r => r.Id == id);
        return null;
    }

    private Vector AimFloor(CCSPlayerController player) => AimFloor(GetRouteAimView(player));

    private Vector AimFloor(RouteAimView view)
    {
        var hit = Trace.TraceShape(view.Eye, view.Angles, view.Pawn, placementCollision);
        if (!hit.DidHit() || hit.IsAllSolid || TraceEntity(hit) == "player")
            throw new InvalidOperationException("Aim at a solid map surface near the point.");
        return new(hit.EndPos.X, hit.EndPos.Y, hit.EndPos.Z + 2);
    }

    private int NearPoint(SavedRouteDraft draft, Vector at, float radius, ISet<int>? preferred = null)
    {
        int result = -1;
        double best = radius * radius;
        for (int i = 0; i < draft.Points.Count; i++)
        {
            var player = DisplayPoint(draft.Points[i]);
            double distance =
                Math.Pow(player.X - at.X, 2) + Math.Pow(player.Y - at.Y, 2) + Math.Pow(player.Z - at.Z, 2);
            if (player.Attack is { } attack)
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

    private void EditSafe(CCSPlayerController player, Action action)
    {
        if (!CanManage(player))
            return;
        try
        {
            action();
        }
        catch (Exception e)
        {
            Console.WriteLine("[ZRTools] Route editor: " + e.Message);
            player.PrintToChat(ChatText.AdminError(e.Message));
        }
    }

    private void StartRoute(CCSPlayerController player, bool branch) => EditSafe(player, () =>
        {
            ResetCycle(player.SteamID);
            var draft = ReadEditor();
            int start = branch ? NearPoint(draft, AimFloor(player), 64) : -1;
            if (branch && start < 0)
                throw new InvalidOperationException("Aim within 64 units of an existing point.");
            if (draft.Routes!.Count >= 1024)
                throw new InvalidOperationException("Maximum route count reached.");
            if (!branch)
            {
                routeInsertions.Remove(player.SteamID);
                pendingRoutes.Add(player.SteamID);
                editingRoutes.Remove(player.SteamID);
                player.PrintToChat(
                    ChatText.AdminPrefix
                        + "New route selected. It will be saved when you place its first point."
                );
                return;
            }
            string id = "route-" + Guid.NewGuid().ToString("N")[..8];
            draft.Routes.Add(new(id, new() { start }));
            CommitEditor(draft);
            routeInsertions.Remove(player.SteamID);
            pendingRoutes.Remove(player.SteamID);
            editingRoutes[player.SteamID] = id;
            player.PrintToChat(
                ChatText.AdminPrefix
                    + $"Started {id}"
                    + (
                        start < 0
                            ? ". Place its first point."
                            : $" from point #{start + 1}. Place its next point."
                    )
            );
        });

    private void SetCrouchPoint(CCSPlayerController player, SavedRouteDraft draft, int node)
    {
        var view = GetRouteAimView(player);
        var saved = draft.Points[node];
        FitRoutePoint(view, new Vector(saved.X, saved.Y, saved.Z), true);
        string before = EditorSnapshot(draft);
        draft.Points[node] = saved with { Movement = "crouch", LadderYaw = null, Attack = null, Ride = null };
        CommitEditor(draft);
        foreach (var cursor in routeInsertions.Values.Where(c => c.Expected == before))
        {
            cursor.Expected = EditorSnapshot(draft);
            cursor.History.Clear();
        }
        player.PrintToChat(ChatText.AdminPrefix + $"Point #{node + 1}: CROUCH.");
    }

    private void SelectAimedRoute(CCSPlayerController player, string id, string snapshot)
    {
        var draft = CheckedEditor(snapshot);
        if (!draft.Routes!.Any(r => r.Id == id))
            throw new InvalidOperationException("Route no longer exists.");
        routeInsertions.Remove(player.SteamID);
        pendingRoutes.Remove(player.SteamID);
        editingRoutes[player.SteamID] = id;
        player.PrintToChat(ChatText.AdminPrefix + $"Selected {id}. Your next point command uses this route.");
    }

    private static bool HasMergedContinuation(SavedRouteDraft draft, SavedRoute path) =>
        path.Closed
        && path.Points.Count > 0
        && RouteInsertion.ClosedWithExit(path.Closed, path.Points[^1], draft.Routes!.Select(r => r.Points));

    // A repeated click can cancel a just-created merge. Resolve it before selecting a path.
    private void SelectCycleOrMerge(CCSPlayerController player, SavedRouteDraft draft, int aimed)
    {
        var paths = draft.Routes!;
        int current = editingRoutes.TryGetValue(player.SteamID, out var id)
            ? paths.FindIndex(r => r.Id == id)
            : -1;
        bool cancelled = false;
        if (quickMerges.Remove(player.SteamID, out var recent) && current < 0 && recent.Point == aimed)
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
                routeInsertions.ContainsKey(player.SteamID),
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
            editingRoutes.Remove(player.SteamID);
            routeInsertions.Remove(player.SteamID);
            routeMarkersDirty = true;
            quickMerges[player.SteamID] = new(
                pick.Route,
                aimed,
                Environment.TickCount64,
                before,
                EditorSnapshot(draft)
            );
            player.PrintToChat(
                ChatText.AdminPrefix
                    + $"Merged into {paths[pick.Route].Id} at #{aimed + 1}. Click again within 3s to cancel. Empty ground starts a separate route."
            );
            return;
        }
        var path = paths[pick.Route];
        var last = path.Points.Count - 1;
        int active = last;
        if (routeInsertions.TryGetValue(player.SteamID, out var prior))
            active = prior.RouteId == path.Id && prior.Expected == EditorSnapshot(draft) ? prior.After : -1;
        if (
            !cancelled
            && current == pick.Route
            && active >= 0
            && active <= last
            && path.Points[active] == aimed
        )
        {
            CycleWaypoint(player, draft, aimed);
            return;
        }
        ResetCycle(player.SteamID);
        editingRoutes[player.SteamID] = path.Id;
        routeInsertions.Remove(player.SteamID);
        if (pick.After < last)
            routeInsertions[player.SteamID] = new()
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
        player.PrintToChat(
            ChatText.AdminPrefix
                + (cancelled ? "Merge cancelled. " : "")
                + $"Selected #{aimed + 1} on {path.Id}. {mode} Click again to cycle type."
        );
        return;
    }

    // The quick bind can edit either team. Resolve an aimed marker and any
    // pending branch first. Only the remaining clicks create a new position.
    private void AddRoutePoint(
        CCSPlayerController player,
        bool ladder = false,
        bool attack = false,
        bool crouch = false,
        bool quick = false
    ) => EditAtAim(player, player =>
        {
            if (quick)
            {
                var steps = CtSteps().ToList();
                int marker = steps.Count == 0 ? -1 : CtPick(GetRouteAimView(player), steps);
                if (marker >= 0)
                {
                    steps.RemoveAt(marker);
                    SaveCt(player, steps, $"Removed CT #{marker + 1}. Following steps renumbered.");
                    return;
                }
            }
            var draft = ReadEditor();
            if (
                quick
                && !pendingRoutes.Contains(player.SteamID)
                && !routeInsertions.ContainsKey(player.SteamID)
                && TryBindRide(player, draft)
            )
                return;
            PointCycle? action = null;
            if (
                quick
                && pointCycles.TryGetValue(player.SteamID, out var cycle)
                && WaypointCycle.StartsBranch(cycle.State)
            )
            {
                if (EditorSnapshot(draft) != cycle.Expected)
                {
                    ResetCycle(player.SteamID);
                    throw new InvalidOperationException("Routes changed. Select the starting point again.");
                }
                if (AimedSavedRoutePoint(player, draft) == cycle.Point)
                {
                    CycleWaypoint(player, draft, cycle.Point);
                    return;
                }
                action = cycle;
            }
            if (action == null && quick && !pendingRoutes.Contains(player.SteamID))
            {
                int aimed = AimedSavedRoutePoint(player, draft);
                if (aimed >= 0)
                {
                    SelectCycleOrMerge(player, draft, aimed);
                    return;
                }
            }
            if (
                action == null
                && !ladder
                && !attack
                && !crouch
                && editingRoutes.TryGetValue(player.SteamID, out var selectedId)
            )
            {
                var selectedRoute = draft.Routes!.FirstOrDefault(r => r.Id == selectedId);
                int aimed = AimedSavedRoutePoint(player, draft);
                if (aimed >= 0 && selectedRoute != null && selectedRoute.Points.Contains(aimed))
                {
                    CycleWaypoint(player, draft, aimed);
                    return;
                }
            }
            if (quick)
                quickMerges.Remove(player.SteamID);
            if (action == null && routeInsertions.TryGetValue(player.SteamID, out var insertion))
            {
                AddInsertionPoint(player, insertion, ladder, attack, crouch);
                return;
            }
            if (
                action == null
                && !ladder
                && !attack
                && !crouch
                && !pendingRoutes.Contains(player.SteamID)
                && !editingRoutes.ContainsKey(player.SteamID)
                && draft.Routes!.Count > 0
            )
            {
                int aimed = NearPoint(draft, AimFloor(player), 32);
                if (aimed >= 0)
                {
                    var matches = draft.Routes.Where(r => r.Points.Contains(aimed)).ToArray();
                    if (matches.Length == 1)
                    {
                        SelectAimedRoute(player, matches[0].Id, EditorSnapshot(draft));
                        return;
                    }
                    if (matches.Length > 1)
                    {
                        if (api == null)
                            throw new InvalidOperationException(
                                "This point belongs to several routes. Select one in the route editor."
                            );
                        string snapshot = EditorSnapshot(draft);
                        var menu = api.CreateMenuWithBack(
                            $"Point #{aimed + 1}: select route",
                            "zr_tools",
                            player
                        );
                        foreach (var match in matches)
                        {
                            string id = match.Id;
                            api.AddMenuOption(menu, id, a =>
                                EditSafe(a, () => SelectAimedRoute(a, id, snapshot))
                            );
                        }
                        api.OpenMenu(menu, player);
                        return;
                    }
                }
            }
            var route = ActiveRoute(player, draft);
            if (action != null)
            {
                if (draft.Routes!.Count >= 1024)
                    throw new InvalidOperationException("Maximum route count reached.");
                route = new("route-" + Guid.NewGuid().ToString("N")[..8], new() { action.Point });
                draft.Routes.Add(route);
            }
            // Empty-ground quick placement shares Start separate route's first-point transaction.
            if (
                route == null
                && (quick || pendingRoutes.Contains(player.SteamID) || draft.Routes!.Count == 0)
            )
            {
                if (draft.Routes!.Count >= 1024)
                    throw new InvalidOperationException("Maximum route count reached.");
                string id = draft.Routes.Count == 0 ? "main" : "route-" + Guid.NewGuid().ToString("N")[..8];
                route = new(id, new());
                draft.Routes.Add(route);
            }
            if (route == null)
                throw new InvalidOperationException("Select or start a route in the route editor.");

            // A merged end has no open tail. Insert on its outgoing edge, asking
            // which one only when the graph offers several continuations.
            if (HasMergedContinuation(draft, route))
            {
                var paths = draft.Routes!;
                var exits = RouteInsertion.Continuations(
                    paths.Select(r => r.Points.ToArray()).ToArray(),
                    route.Points[^1]
                );
                string snapshot = EditorSnapshot(draft);
                if (exits.Length != 1)
                {
                    if (api == null || exits.Length == 0)
                        throw new InvalidOperationException(
                            "Choose the outgoing segment in the route editor."
                        );
                    var menu = api.CreateMenuWithBack(
                        $"Point #{route.Points[^1] + 1}: insert before",
                        "zr_tools",
                        player
                    );
                    foreach (var exit in exits)
                    {
                        string id = paths[exit.Route].Id;
                        api.AddMenuOption(menu, $"Point #{exit.Next + 1} ({id})", a =>
                            EditSafe(a, () => BeginInsertion(a, id, exit.After, snapshot))
                        );
                    }
                    api.OpenMenu(menu, player);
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
                AddInsertionPoint(player, cursor, ladder, attack, crouch);
                if (cursor.History.Count > 0)
                {
                    editingRoutes[player.SteamID] = cursor.RouteId;
                    routeInsertions[player.SteamID] = cursor;
                    quickMerges.Remove(player.SteamID);
                    routeMarkersDirty = true;
                }
                return;
            }
            var view = GetRouteAimView(player);
            var ride = ladder || attack || crouch ? null : PickRide(view);
            var (picked, attackPick) =
                ride == null ? PickRouteInteraction(view, ladder, attack, crouch) : (null, null);
            attack = attackPick != null;
            WarnRaisedAttack(player, attackPick);
            ladder = picked != null;
            var at = attackPick?.Stand ?? picked?.Position ?? AimFloor(view);
            int existing = NearPoint(draft, at, 32, route.Points.ToHashSet());
            bool explicitCrouch = crouch;
            if (existing < 0 && !ladder && !attack)
            {
                at = FitRouteMovement(view, at, ref crouch);
                existing = NearPoint(draft, at, 32, route.Points.ToHashSet());
            }
            if (route.Points.Count == 0 && existing >= 0)
                throw new InvalidOperationException("Aim at empty ground to start a separate route.");
            if (action != null && existing >= 0)
                throw new InvalidOperationException(
                    "Place the first new waypoint away from existing markers."
                );
            if (explicitCrouch && existing >= 0)
            {
                SetCrouchPoint(player, draft, existing);
                return;
            }
            if (ladder && existing >= 0)
            {
                SetLadderPoint(player, draft, existing, picked!.Yaw);
                return;
            }
            if (attack && existing >= 0)
            {
                SetAttackPoint(player, draft, existing, attackPick!.Target);
                return;
            }
            if (!ladder && route.Points.Count > 0 && existing == route.Points[^1])
            {
                CycleWaypoint(player, draft, existing);
                return;
            }
            if (route.Closed)
            {
                int index = draft.Routes!.IndexOf(route);
                route = route with { Closed = false };
                draft.Routes[index] = route;
            }
            if (route.Points.Count > 0 && existing == route.Points[^1])
                throw new InvalidOperationException("That is already this route's last point.");
            int previous = route.Points.Count > 0 ? route.Points[^1] : -1;
            if (
                existing >= 0
                && previous >= 0
                && (
                    route.Points.Contains(existing)
                    || RouteInsertion.WouldLoop(draft.BuildGraph().Next, previous, existing)
                )
            )
                throw new InvalidOperationException(
                    "That link would loop back to an earlier point. Aim directly at its marker to select it."
                );
            if (existing >= 0)
            {
                route.Points.Add(existing);
                int index = draft.Routes!.IndexOf(route);
                draft.Routes[index] = route with { Closed = true };
            }
            else
            {
                if (draft.Points.Count >= 4096)
                    throw new InvalidOperationException("Maximum point count reached.");
                existing = draft.Points.Count;
                draft.Points.Add(
                    new(
                        at.X,
                        at.Y,
                        at.Z,
                        view.Angles.Y,
                        player.SteamID,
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
                route.Points.Add(existing);
            }
            if (previous >= 0)
                draft.Weights!.RemoveAll(w => w.From == previous);
            CommitEditor(draft);
            if (action != null)
            {
                routeInsertions.Remove(player.SteamID);
                quickMerges.Remove(player.SteamID);
            }
            pendingRoutes.Remove(player.SteamID);
            quickMerges.Remove(player.SteamID);
            if (draft.Routes!.First(r => r.Id == route.Id).Closed)
            {
                editingRoutes.Remove(player.SteamID);
                routeInsertions.Remove(player.SteamID);
                routeMarkersDirty = true;
            }
            else
                editingRoutes[player.SteamID] = route.Id;
            player.PrintToChat(
                ChatText.AdminPrefix
                    + $"Saved {(ride != null ? "attached RIDE " : attack ? "attack " : ladder ? "ladder " : "")}point #{existing + 1} on {route.Id}."
                    + (
                        draft.Routes!.First(r => r.Id == route.Id).Closed
                            ? " Merged into existing point; route finished."
                            : ""
                    )
            );
        });

    private void UndoRoutePoint(CCSPlayerController player) => EditSafe(player, () =>
        {
            if (routeInsertions.TryGetValue(player.SteamID, out var insertion))
            {
                UndoInsertion(player, insertion);
                return;
            }
            var draft = ReadEditor();
            var route = ActiveRoute(player, draft)
                ?? throw new InvalidOperationException("Select a route first.");
            if (route.Points.Count == 0)
                throw new InvalidOperationException("This route is empty.");
            int previous = route.Points.Count > 1 ? route.Points[^2] : -1;
            route.Points.RemoveAt(route.Points.Count - 1);
            draft.Routes![draft.Routes.IndexOf(route)] = route with { Closed = false };
            draft.Weights!.RemoveAll(w => w.From == previous);
            var used = draft.Routes.SelectMany(r => r.Points).Distinct().OrderBy(i => i).ToArray();
            var remap = used.Select((old, index) => (old, index)).ToDictionary(i => i.old, i => i.index);
            var compact = draft with
            {
                Points = used.Select(i => draft.Points[i]).ToList(),
                Routes = draft
                    .Routes.Select(r => r with { Points = r.Points.Select(i => remap[i]).ToList() })
                    .ToList(),
                Weights = draft
                    .Weights.Where(w => remap.ContainsKey(w.From) && remap.ContainsKey(w.To))
                    .Select(w => new SavedWeight(remap[w.From], remap[w.To], w.Percent))
                    .ToList(),
            };
            CommitEditor(compact);
            player.PrintToChat(
                ChatText.AdminPrefix + "Removed this route's last point. Shared points are preserved."
            );
        });

    private void DeleteOrEditCt(CCSPlayerController player) => EditAtAim(player, player =>
        {
            var view = GetRouteAimView(player);
            bool button = CtButton(view) != null;
            bool ct = CtPick(view, CtSteps()) >= 0;
            if (CtStep.UseCtEditor(button, ct, AimedSavedRoutePoint(player, ReadEditor()) >= 0))
            {
                EditCt(player, "cycle");
                return;
            }
            DeleteRoutePoint(player);
        });

    private void DeleteRoutePoint(CCSPlayerController player) => EditSafe(player, () =>
        {
            var draft = ReadEditor();
            int node = AimedSavedRoutePoint(player, draft);
            if (node < 0)
                throw new InvalidOperationException(
                    "Aim at a zombie marker to delete it. Use css_zr_zombie_waypoint to delete a CT marker."
                );
            var graph = draft.BuildGraph();
            var plan = RouteDeletion.Plan(
                graph,
                draft.Routes!.Select(r => r.Points.ToArray()).ToArray(),
                node,
                draft.Routes!.Select(r => r.Closed).ToArray()
            );
            var remap = plan
                .KeptPoints.Select((old, index) => (old, index))
                .ToDictionary(i => i.old, i => i.index);
            var routes = draft
                .Routes!.Select((route, index) => route with { Points = plan.Routes[index].ToList() })
                .Where(route => route.Points.Count > 0)
                .ToList();
            foreach (var connection in plan.Connections)
                routes.Add(new("join-" + Guid.NewGuid().ToString("N")[..8], connection.ToList(), true));
            var updated = draft with
            {
                Points = plan.KeptPoints.Select(i => draft.Points[i]).ToList(),
                Routes = routes,
                Weights = draft
                    .Weights!.Where(w =>
                        w.From != node && w.To != node && !plan.ChangedSources.Contains(w.From)
                    )
                    .Select(w => new SavedWeight(remap[w.From], remap[w.To], w.Percent))
                    .ToList(),
            };
            // Deleting an actual terminal endpoint reopens the route for appending.
            var updatedGraph = updated.BuildGraph();
            var originalRoutes = draft.Routes!.ToDictionary(route => route.Id);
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
            bool wasInserting = routeInsertions.ContainsKey(player.SteamID);
            CommitEditor(updated);
            RebaseInsertionsAfterDeletion(draft, updated, node, remap);
            string continuation = wasInserting
                ? (
                    routeInsertions.TryGetValue(player.SteamID, out var cursor)
                        ? $" Insertion continues before point #{cursor.Next + 1}."
                        : " Insertion ended; append normally at an open end, or choose Insert after a point to select a junction continuation."
                )
                : "";
            player.PrintToChat(
                ChatText.AdminPrefix
                    + $"Deleted point #{node + 1}. {updated.Points.Count} points remain."
                    + continuation
            );
        });

    private void DeleteRoutePointAndConnections(CCSPlayerController player) => EditSafe(player, () =>
        {
            var draft = ReadEditor();
            int node = AimedSavedRoutePoint(player, draft);
            if (node < 0)
                throw new InvalidOperationException("Aim at a saved route point.");
            var graph = draft.BuildGraph();
            var plan = RouteDeletion.Disconnect(
                graph,
                draft.Routes!.Select(r => r.Points.ToArray()).ToArray(),
                node
            );
            var remap = plan
                .KeptPoints.Select((old, index) => (old, index))
                .ToDictionary(pair => pair.old, pair => pair.index);
            var used = new HashSet<int>();
            var paths = plan
                .Segments.Select(segment =>
                {
                    var old = draft.Routes![segment.SourceRoute];
                    return new SavedRoute(
                        used.Add(segment.SourceRoute)
                            ? old.Id
                            : old.Id + "-cut-" + Guid.NewGuid().ToString("N")[..8],
                        segment.Points.ToList(),
                        old.Closed && segment.KeepsOriginalEnd
                    );
                })
                .ToList();
            var updated = draft with
            {
                Points = plan.KeptPoints.Select(i => draft.Points[i]).ToList(),
                Routes = paths,
                Weights = draft
                    .Weights!.Where(w =>
                        w.From != node && w.To != node && !plan.ChangedSources.Contains(w.From)
                    )
                    .Select(w => new SavedWeight(remap[w.From], remap[w.To], w.Percent))
                    .ToList(),
            };
            CommitEditor(updated);
            routeInsertions.Clear();
            player.PrintToChat(
                ChatText.AdminPrefix
                    + $"Deleted point #{node + 1} and every connection through it. Remaining path sections stay separate; insertion mode ended."
            );
        });

    private void RegisterRoutePointCommands()
    {
        foreach (var name in new[] { "css_zr_ride", "css_zrride" })
            AddCommand(name, "Bind an existing RIDE number to the aimed platform top.", (p, c) =>
            {
                if (p != null)
                    AttachRide(p, c.ArgCount == 2 ? c.GetArg(1) : "");
            });
        foreach (string cmd in new[] { "css_zrwin", "css_zr_zombie_win" })
            AddCommand(cmd, "Toggle WIN on the aimed zombie waypoint", (player, c) =>
            {
                if (player != null)
                    ToggleZombieWin(player);
            });
        RegisterAttackPointCommands();
        foreach (string command in new[] { "css_zr_route_delete_all", "css_zrroutedeleteall" })
            AddCommand(
                command,
                "Delete the aimed point and all connections without reconnecting paths",
                (player, c) =>
                {
                    if (player != null)
                        DeleteRoutePointAndConnections(player);
                }
            );
        foreach (string command in new[] { "css_zr_route_crouch", "css_zrroutecrouch" })
            AddCommand(command, "Place a crouch point or convert the aimed point", (player, c) =>
            {
                if (player != null)
                    AddRoutePoint(player, crouch: true);
            });
        foreach (string command in new[] { "css_zr_route_jump", "css_zrroutejump" })
            AddCommand(
                command,
                "Cycle the aimed point: normal / jump / slow / wait / stack / ride / crouch / lock / try / branch / new route",
                (player, c) =>
                {
                    if (player != null)
                        CycleAimedWaypoint(player);
                }
            );
        AddCommand("css_zr_route_ladder", "Add a ladder climb point at the crosshair", (player, c) =>
        {
            if (player != null)
                AddRoutePoint(player, true);
        });
        AddCommand("css_zrrouteladder", "Add a ladder climb point at the crosshair", (player, c) =>
        {
            if (player != null)
                AddRoutePoint(player, true);
        });
        RegisterLadderSurfaceProbe();
        AddCommand("css_zr_route_probe_at", "Read-only placement replay at coordinates", PlacementProbeAt);
        AddCommand("css_zr_route_probe", "Read-only placement trace diagnostics", PlacementProbe);
        AddCommand("css_zrrouteprobe", "Read-only placement trace diagnostics", PlacementProbe);
        RegisterListener<Listeners.OnMapStart>(_ =>
        {
            editorMap++;
            detachedStarts.Clear();
            pointCycles.Clear();
            editingRoutes.Clear();
            pendingRoutes.Clear();
            routeInsertions.Clear();
            quickMerges.Clear();
        });
        RegisterListener<Listeners.OnClientDisconnectPost>(slot =>
        {
            var player = Utilities.GetPlayerFromSlot(slot);
            if (player != null)
            {
                ResetCycle(player.SteamID);
                quickMerges.Remove(player.SteamID);
                editingRoutes.Remove(player.SteamID);
                pendingRoutes.Remove(player.SteamID);
                routeInsertions.Remove(player.SteamID);
            }
        });
        AddCommand(
            "css_zr_route_insert",
            "Insert points after the aimed point on the selected route",
            (player, c) =>
            {
                if (player != null)
                    StartInsertion(player);
            }
        );
        AddCommand(
            "css_zrrouteinsert",
            "Insert points after the aimed point on the selected route",
            (player, c) =>
            {
                if (player != null)
                    StartInsertion(player);
            }
        );
        AddCommand("css_zr_route_insert_stop", "Finish inserting points", (player, c) =>
        {
            if (player != null)
                FinishInsertion(player);
        });
        AddCommand("css_zrrouteinsertstop", "Finish inserting points", (player, c) =>
        {
            if (player != null)
                FinishInsertion(player);
        });
        AddCommand(
            "css_zr_human_waypoint",
            "Cycle CT marker, delete zombie point or place CT marker on empty ground",
            (player, c) =>
            {
                if (player != null)
                    DeleteOrEditCt(player);
            }
        );
        AddCommand(
            "css_zrhumanwaypoint",
            "Cycle CT marker, delete zombie point or place CT marker on empty ground",
            (player, c) =>
            {
                if (player != null)
                    DeleteOrEditCt(player);
            }
        );
        foreach (var name in new[] { "css_zr_zombie_waypoint", "css_zrzombiewaypoint" })
            AddCommand(
                name,
                "Select, cycle, merge or place a waypoint. Aim at a platform top to attach RIDE.",
                (player, c) =>
                {
                    if (player != null)
                        AddRoutePoint(player, quick: true);
                }
            );
        AddCommand("css_zr_route_undo", "Undo the selected route's last point", (player, c) =>
        {
            if (player != null)
                UndoRoutePoint(player);
        });
        AddCommand("css_zrrouteundo", "Undo the selected route's last point", (player, c) =>
        {
            if (player != null)
                UndoRoutePoint(player);
        });
        AddCommand("css_zr_route_new", "Start a separate route", (player, c) =>
        {
            if (player != null)
                StartRoute(player, false);
        });
        AddCommand("css_zrroutenew", "Start a separate route", (player, c) =>
        {
            if (player != null)
                StartRoute(player, false);
        });
        AddCommand("css_zr_route_branch", "Start a branch at the aimed point", (player, c) =>
        {
            if (player != null)
                StartRoute(player, true);
        });
        AddCommand("css_zrroutebranch", "Start a branch at the aimed point", (player, c) =>
        {
            if (player != null)
                StartRoute(player, true);
        });
    }

    private object RouteEditorMenu(CCSPlayerController player)
    {
        var menu = api!.CreateMenuWithBack("Zombie Route Editor", "zr_tools", player);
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
            var draft = ReadEditor();
            var active = ActiveRoute(player, draft);
            api.AddMenuOption(
                menu,
                $"Editing: {active?.Id ?? (pendingRoutes.Contains(player.SteamID) ? "new (first point pending)" : "none")}{(routeInsertions.ContainsKey(player.SteamID) ? " [INSERT]" : "")}; {draft.Routes!.Count} routes / {draft.Points.Count} points",
                _ => { },
                true
            );
            if (routeViewers.ContainsKey(player.SteamID))
                api.AddMenuOption(
                    menu,
                    "Zombies: light red (brighter when selected) | CT: blue",
                    _ => { },
                    true
                );
            api.AddMenuOption(menu, "Insert points after aimed point", StartInsertion);
            if (routeInsertions.ContainsKey(player.SteamID))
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

    private object ActivateRouteMenu(CCSPlayerController player)
    {
        var menu = api!.CreateMenuWithBack("Activate route", "zr_tools", player);
        var draft = ReadEditor();
        string snapshot = JsonSerializer.Serialize(draft, RouteJson);
        foreach (var route in draft.Routes!)
        {
            string id = route.Id;
            api.AddMenuOption(
                menu,
                $"{id} ({route.Points.Count} points)"
                    + (HasMergedContinuation(draft, route) ? " [merged]" : ""),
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
        var draft = ReadEditor();
        string snapshot = JsonSerializer.Serialize(draft, RouteJson);
        var graph = draft.BuildGraph();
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
            api.AddMenuOption(menu, $"To point #{target + 1}: {value:0.##}%", player =>
                EditSafe(player, () =>
                {
                    CheckedEditor(snapshot);
                    api.OpenMenu(WeightMenu(player, node, target), player);
                })
            );
        }
        api.AddMenuOption(menu, "Reset to equal percentages", player =>
            EditSafe(player, () =>
            {
                var current = CheckedEditor(snapshot);
                current.Weights!.RemoveAll(w => w.From == node);
                CommitEditor(current);
                api.OpenMenu(JunctionMenu(player, node), player);
            })
        );
        return menu;
    }

    private object WeightMenu(CCSPlayerController admin, int node, int target)
    {
        var draft = ReadEditor();
        string snapshot = JsonSerializer.Serialize(draft, RouteJson);
        var graph = draft.BuildGraph();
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
            api.AddMenuOption(menu, $"Set {value:0}%", player =>
                EditSafe(player, () =>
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
                    api.OpenMenu(JunctionMenu(player, node), player);
                })
            );
        }
        return menu;
    }
}
