using System.Drawing;
using CounterStrikeSharp.API;
using CounterStrikeSharp.API.Core;
using CounterStrikeSharp.API.Modules.Admin;
using CounterStrikeSharp.API.Modules.Timers;
using CounterStrikeSharp.API.Modules.Utils;
using Nvm.Routes;

namespace Nvm.ZRTools;

public sealed partial class ZRTools
{
    private static readonly Color ZombieMarker = Color.FromArgb(255, 127, 127);
    private static readonly Color SelectedZombieMarker = Color.FromArgb(255, 192, 192);

    private static void StyleZombieBeam(CBeam beam, bool selected, float width)
    {
        beam.Render = selected ? SelectedZombieMarker : ZombieMarker;
        beam.HDRColorScale = selected ? 3.5f : 2.5f;
        beam.Width = beam.EndWidth = width;
    }

    private static readonly Color CtMarker = Color.DeepSkyBlue;
    private RouteGraph routeGraph = new(Array.Empty<GraphPoint>(), Array.Empty<int[]>());
    private SavedRoute[] routeCacheRoutes = Array.Empty<SavedRoute>();
    private string routeCacheMap = "",
        routeCacheStamp = "",
        routeViewSignature = "";
    private SavedRoutePoint[] routeCache = Array.Empty<SavedRoutePoint>();
    private readonly Dictionary<ulong, MarkerMode> routeViewers = new();
    private Dictionary<int, HashSet<RouteMarkerEdge>> routeViewerEdges = new();

    private sealed record RouteMarkerBeam(
        CBeam Beam,
        RouteMarkerEdge Edge,
        bool Active,
        bool Shared = false,
        ulong TextViewer = 0
    );

    private readonly List<RouteMarkerBeam> routeBeams = new();
    private readonly HashSet<ulong> detailViewers = new();
    private readonly List<CPointWorldText> detailLabels = new();
    private readonly List<CPointWorldText> routePointLabels = new();
    private CounterStrikeSharp.API.Modules.Timers.Timer? routeMarkerTimer;
    private bool routeMarkersDirty = true,
        routeMarkersMapChanging;

    private SavedRoutePoint[] CurrentRoutePoints()
    {
        string map = Server.MapName;
        if (string.IsNullOrWhiteSpace(map))
            return Array.Empty<SavedRoutePoint>();
        try
        {
            string path = RouteDraftPath(map);
            var file = new FileInfo(path);
            string stamp = file.Exists ? $"{file.LastWriteTimeUtc.Ticks}:{file.Length}" : "missing";
            if (routeCacheMap != map || routeCacheStamp != stamp)
            {
                routeCacheMap = map;
                routeCacheStamp = stamp;
                routeCache = Array.Empty<SavedRoutePoint>();
                routeCacheRoutes = Array.Empty<SavedRoute>();
                routeGraph = new(Array.Empty<GraphPoint>(), Array.Empty<int[]>());
                routeMarkersDirty = true;
                try
                {
                    var d = LoadRouteDraft(map, path, out routeGraph);
                    routeCache = d.Points.ToArray();
                    routeCacheRoutes = d.Routes!.ToArray();
                }
                catch (Exception e)
                {
                    Console.WriteLine("[ZRTools] Route tools: " + e.Message);
                }
            }
        }
        catch (Exception e)
        {
            Console.WriteLine("[ZRTools] Route tools: " + e.Message);
            routeCache = Array.Empty<SavedRoutePoint>();
        }
        return routeCache;
    }

    private void InvalidateRouteTools()
    {
        routeCacheMap = routeCacheStamp = "";
        routeMarkersDirty = true;
    }

    private void RouteToolsChanged()
    {
        InvalidateRouteTools();
        RefreshAutoBotsDefault();
        UpdateRouteMarkers();
    }

    // Guest visibility is scoped to the current connection and grants no editor permissions.
    private readonly Dictionary<int, ulong> sharedMarkerViewers = new();

    private bool MarkerViewer(CCSPlayerController p) =>
        p.IsValid
        && !p.IsBot
        && !p.IsHLTV
        && RouteMarkerSelection.CanView(
            p.SteamID,
            routeViewers.ContainsKey(p.SteamID) && CanManage(p),
            sharedMarkerViewers.GetValueOrDefault(p.Slot)
        );

    private object MarkerPlayerMenu(CCSPlayerController admin)
    {
        var menu = api!.CreateMenuWithBack("Player route markers", "zr_tools", admin);
        if (!CanManage(admin))
            return menu;
        var players = Utilities
            .GetPlayers()
            .Where(p => p.IsValid && !p.IsBot && !p.IsHLTV && p.SteamID != 0 && p.Slot != admin.Slot)
            .OrderBy(p => p.PlayerName)
            .ToArray();
        if (players.Length == 0)
            api.AddMenuOption(menu, "No other players connected", _ => { }, true);
        foreach (var player in players)
        {
            int slot = player.Slot;
            ulong id = player.SteamID;
            var userId = player.UserId;
            api.AddMenuOption(
                menu,
                $"{player.PlayerName} [{(MarkerViewer(player) ? "ON" : "OFF")}]",
                caller =>
                {
                    if (!CanManage(caller))
                        return;
                    var target = Utilities.GetPlayerFromSlot(slot);
                    if (
                        target is not { IsValid: true, IsBot: false, IsHLTV: false }
                        || target.SteamID != id
                        || target.UserId != userId
                        || !AdminManager.CanPlayerTarget(caller, target)
                    )
                    {
                        caller.PrintToChat(
                            ChatText.AdminError("Player unavailable or outside your permissions.")
                        );
                        return;
                    }
                    bool enable = !MarkerViewer(target);
                    sharedMarkerViewers.Remove(slot);
                    if (enable)
                        sharedMarkerViewers[slot] = id;
                    else
                        routeViewers.Remove(id);
                    routeMarkersDirty = true;
                    UpdateRouteMarkers();
                    caller.PrintToChat(
                        $"{ChatText.AdminPrefix}Route markers {ChatText.State(enable)} for {ChatText.Player(target.PlayerName)}."
                    );
                    target.PrintToChat(
                        $"{ChatText.Prefix}An admin turned route markers {ChatText.State(enable)} for you."
                    );
                    Server.NextFrame(() =>
                    {
                        if (api != null && CanManage(caller))
                            api.OpenMenu(MarkerPlayerMenu(caller), caller);
                    });
                },
                !AdminManager.CanPlayerTarget(admin, player)
            );
        }
        return menu;
    }

    private void RegisterRouteMarkers()
    {
        RegisterListener<Listeners.OnClientDisconnect>(slot =>
        {
            sharedMarkerViewers.Remove(slot);
            if (routeViewerEdges.Remove(slot))
                routeMarkersDirty = true;
        });
        RegisterDiagnosticMarkers();
        if (!string.IsNullOrEmpty(Server.MapName))
            LoadWorkshopRevision(Server.MapName);
        AddCommand(
            "css_zr_route_arrows_show",
            "Server console: enable arrows for a connected route admin by name or SteamID",
            (p, c) =>
            {
                if (p != null)
                    return;
                if (c.ArgCount != 2)
                {
                    c.ReplyToCommand("Usage: css_zr_route_arrows_show name-or-steamid");
                    return;
                }
                var matches = Utilities
                    .GetPlayers()
                    .Where(a =>
                        !a.IsBot
                        && a.IsValid
                        && (
                            a.SteamID.ToString() == c.GetArg(1)
                            || a.PlayerName.Equals(c.GetArg(1), StringComparison.OrdinalIgnoreCase)
                        )
                        && CanManage(a)
                    )
                    .ToArray();
                if (matches.Length != 1)
                {
                    c.ReplyToCommand("Expected exactly one connected route admin.");
                    return;
                }
                routeViewers.TryAdd(matches[0].SteamID, MarkerMode.Markers);
                routeMarkersDirty = true;
                UpdateRouteMarkers();
                c.ReplyToCommand($"[ZRTools] Route arrows ON for {matches[0].PlayerName}.");
            }
        );
        AddCommand("css_zr_route_arrows", "Cycle markers: off, markers, numbers and map versions", (p, c) =>
        {
            if (p != null && CanManage(p))
                ToggleRouteMarkers(p);
        });
        AddCommand("css_zrroutearrows", "Cycle markers: off, markers, numbers and map versions", (p, c) =>
        {
            if (p != null && CanManage(p))
                ToggleRouteMarkers(p);
        });
        RegisterListener<Listeners.CheckTransmit>(list =>
        {
            foreach (var (info, player) in list)
            {
                HashSet<RouteMarkerEdge>? active = null;
                bool enabled = player != null && routeViewerEdges.TryGetValue(player.Slot, out active);
                if (!enabled || !detailViewers.Contains(player!.SteamID))
                    foreach (var label in detailLabels)
                        if (label.IsValid)
                            info.TransmitEntities.Remove(label);
                if (!enabled)
                    foreach (var label in routePointLabels)
                        if (label.IsValid)
                            info.TransmitEntities.Remove(label);
                foreach (var marker in routeBeams)
                    if (
                        marker.Beam.IsValid
                        && !(
                            marker.Shared
                                ? enabled && player?.SteamID == marker.TextViewer
                                : RouteMarkerSelection.Visible(
                                    enabled,
                                    active?.Contains(marker.Edge) ?? false,
                                    marker.Active
                                )
                        )
                    )
                        info.TransmitEntities.Remove(marker.Beam);
            }
        });
        RegisterListener<Listeners.OnMapStart>(map =>
        {
            LoadWorkshopRevision(map);
            routeMarkersMapChanging = false;
            ClearRouteMarkers();
            routeViewerEdges = new();
            routeViewSignature = "";
            InvalidateRouteTools();
        });
        RegisterListener<Listeners.OnMapEnd>(() =>
        {
            routeMarkersMapChanging = true;
            ClearRouteMarkers();
            routeViewerEdges = new();
            routeViewSignature = "";
        });
        RegisterEventHandler<EventRoundStart>(
            (e, i) =>
            {
                routeMarkersDirty = true;
                Server.NextWorldUpdate(UpdateRouteMarkers);
                return HookResult.Continue;
            }
        );
        routeMarkerTimer = AddTimer(1, UpdateRouteMarkers, TimerFlags.REPEAT);
    }

    // SimpleAdmin 1.9 expects a menu factory even for a single action. Rebuild
    // its category so SimpleAdmin still applies permissions and menu ordering.
    private object CycleMarkerMenu(CCSPlayerController admin)
    {
        if (CanManage(admin))
            ToggleRouteMarkers(admin);
        return ReopenToolsMenu(admin);
    }

    private object ReopenToolsMenu(CCSPlayerController admin)
    {
        var type = api!.GetType().Assembly.GetType("CS2_SimpleAdmin.Menus.MenuManager");
        if (type?.GetProperty("Instance")?.GetValue(null) is not { } instance)
            return api.CreateMenuWithBack("Zombie Escape tools", "zr_tools", admin);

        dynamic manager = instance;
        dynamic category = manager.GetMenuCategories()["zr_tools"];
        object menu = manager.CreateCategoryMenuPublic(category, admin);

        // The factory caller assigns the previous category as this menu's
        // parent after we return. Restore the main Back action on the next frame
        // so repeated clicks don't stack copies of the category.
        Server.NextFrame(() =>
        {
            if (api == null || !admin.IsValid || !CanManage(admin))
                return;
            Action<CCSPlayerController> back = p => manager.OpenMainMenu(p);
            ((dynamic)menu).WithBackAction(back);
            api.OpenMenu(menu, admin);
        });
        return menu;
    }

    private void ToggleRouteMarkers(CCSPlayerController admin)
    {
        var mode = RouteMarkerSelection.Next(routeViewers.GetValueOrDefault(admin.SteamID));
        sharedMarkerViewers.Remove(admin.Slot);
        if (mode == MarkerMode.Off)
            routeViewers.Remove(admin.SteamID);
        else
            routeViewers[admin.SteamID] = mode;
        routeMarkersDirty = true;
        UpdateRouteMarkers();
        admin.PrintToChat(
            ChatText.AdminPrefix
                + RouteMarkerSelection.Describe(mode)
                + $". Next: {RouteMarkerSelection.Next(mode)}."
        );
        if (mode == MarkerMode.Details)
            PrintWorkshopRevision(admin);
    }

    private void UpdateRouteMarkers()
    {
        if (routeMarkersMapChanging)
            return;
        var points = CurrentRoutePoints();
        var viewers = Utilities.GetPlayers().Where(MarkerViewer).ToArray();
        var selections = new Dictionary<int, HashSet<RouteMarkerEdge>>();
        var signature = new List<string>();
        detailViewers.Clear();
        foreach (var viewer in viewers.OrderBy(p => p.Slot))
        {
            string? selected = null;
            if (!pendingRoutes.Contains(viewer.SteamID))
            {
                if (editingRoutes.TryGetValue(viewer.SteamID, out var id))
                    selected = id;
            }
            var route = routeCacheRoutes.FirstOrDefault(r => r.Id == selected);
            selections[viewer.Slot] = RouteMarkerSelection.Edges(
                route?.Points ?? new List<int>(),
                routeGraph.Next,
                routeGraph.Points
            );
            bool details =
                routeViewers.GetValueOrDefault(viewer.SteamID) == MarkerMode.Details && CanManage(viewer);
            if (details)
                detailViewers.Add(viewer.SteamID);
            signature.Add($"{viewer.Slot}:{viewer.SteamID}:{selected}:{details}");
        }
        routeViewerEdges = selections;
        string current = string.Join("|", signature);
        if (current != routeViewSignature)
        {
            routeMarkersDirty = true;
            routeViewSignature = current;
        }
        if (viewers.Length == 0)
        {
            ClearRouteMarkers();
            return;
        }
        foreach (var update in movingMarkers)
            update();
        UpdateRouteLettering(viewers);
        if (
            !routeMarkersDirty
            && routeBeams.All(b => b.Beam.IsValid)
            && routePointLabels.All(t => t.IsValid)
            && detailLabels.All(t => t.IsValid)
        )
            return;
        ClearRouteMarkers();
        routeMarkersDirty = false;
        DrawCtMarkers();
        foreach (var viewer in viewers)
        {
            if (
                pointCycles.TryGetValue(viewer.SteamID, out var mode)
                && mode.Point < points.Length
                && WaypointCycle.ActionLabel(mode.State) is { Length: > 0 } label
            )
            {
                var anchor = points[mode.Point];
                DrawRouteLettering(
                    new(mode.Point, -5),
                    anchor with
                    {
                        Z = anchor.Z + 56,
                    },
                    viewer.SteamID,
                    label
                );
            }
        }
        var edges = new List<RouteMarkerEdge>();
        for (int i = 0; i < points.Length; i++)
        {
            if (RouteWait.Label(points[i].Movement).Length > 0)
                edges.Add(new(i, -4));
            else if (points[i].Movement == "attack")
                edges.Add(new(i, -3));
            else if (points[i].Movement == "ladder")
                edges.Add(new(i, -2));
            else if (routeGraph.Next[i].Length == 0)
                edges.Add(new(i, -1));
            else
                foreach (int next in routeGraph.Next[i])
                    edges.Add(new(i, next));
        }
        if (edges.Count > 512)
        {
            Console.WriteLine(
                "[ZRTools] Route visualization limited to 512 outgoing/terminal markers; playback is unchanged."
            );
            return;
        }
        foreach (int point in edges.Select(e => e.From).Distinct())
            DrawRoutePointLabel(point, points[point]);
        var selectedEdges = selections.Values.SelectMany(e => e).ToHashSet();
        foreach (var edge in edges)
        {
            DrawRouteMarker(edge, false, points);
            if (selectedEdges.Contains(edge))
                DrawRouteMarker(edge, true, points);
        }
        for (int from = 0; from < points.Length; from++)
            foreach (int to in routeGraph.Next[from])
            {
                var edge = new RouteMarkerEdge(from, to);
                DrawRouteConnection(edge, false, points);
                if (selectedEdges.Contains(edge))
                    DrawRouteConnection(edge, true, points);
            }
    }

    private static readonly Color WinPurple = Color.FromArgb(195, 85, 255);

    private void DrawWinBeacon(int index, SavedRoutePoint point)
    {
        // Only probe when creating the beacon. Reserve room for both lines and a margin.
        var ceiling = Trace.TraceEndShape(
            new Vector(point.X, point.Y, point.Z + 8),
            new Vector(point.X, point.Y, point.Z + 192),
            null,
            placementCollision
        );
        float clearance =
            ceiling.IsAllSolid ? 80
            : ceiling.DidHit() ? ceiling.EndPos.Z - point.Z
            : 192;
        float scale = Math.Clamp((clearance - 24) / 60, .45f, 1f);
        float height = Math.Clamp(clearance - 60 * scale, 12, 82);
        Console.WriteLine(
            $"[ZRTools] WIN beacon #{index + 1} clearance={clearance:F1} bar={height:F1} scale={scale:F2}"
        );
        var beam = Utilities.CreateEntityByName<CBeam>("beam");
        if (beam == null)
        {
            routeMarkersDirty = true;
            return;
        }
        beam.Render = WinPurple;
        beam.HDRColorScale = 2.5f;
        beam.Width = beam.EndWidth = 8;
        beam.Teleport(new Vector(point.X, point.Y, point.Z + 4), new QAngle(0, 0, 0), null);
        beam.EndPos.X = point.X;
        beam.EndPos.Y = point.Y;
        beam.EndPos.Z = point.Z + height;
        beam.DispatchSpawn();
        // A non-selectable edge keeps the same color for all marker viewers.
        routeBeams.Add(new(beam, new RouteMarkerEdge(index, -6), false));
        DrawMarkerLabel(point, "ZOMBIE WIN", height + 28 * scale, WinPurple, .58f * scale);
        DrawMarkerLabel(point, "Condition", height + 6 * scale, WinPurple, .48f * scale);
    }

    private void DrawRoutePointLabel(int index, SavedRoutePoint point)
    {
        if (point.Win)
            DrawWinBeacon(index, point);
        if (detailViewers.Count == 0)
            return;
        DrawMarkerLabel(
            point,
            WaypointVersion.Label(index + 1, point.MapVersion),
            point.Win ? 10 : 44,
            ZombieMarker,
            .22f,
            details: true
        );
    }

    // World text lies in the local XY plane. Put its vertical axis along world Z
    // so REORIENT_AROUND_UP can turn the face toward each viewer.
    private static QAngle UprightLabelAngles() => new(0, 0, 90);

    private void DrawMarkerLabel(
        SavedRoutePoint point,
        string label,
        float offset,
        Color color,
        float scale,
        bool details = false
    )
    {
        var text = Utilities.CreateEntityByName<CPointWorldText>("point_worldtext");
        if (text == null)
        {
            routeMarkersDirty = true;
            return;
        }
        text.MessageText = label;
        text.FontName = "Arial";
        text.Enabled = true;
        text.Fullbright = true;
        text.DrawBackground = false;
        text.FontSize = 32;
        text.WorldUnitsPerPx = scale;
        text.Color = color;
        text.JustifyHorizontal = PointWorldTextJustifyHorizontal_t.POINT_WORLD_TEXT_JUSTIFY_HORIZONTAL_CENTER;
        text.JustifyVertical = PointWorldTextJustifyVertical_t.POINT_WORLD_TEXT_JUSTIFY_VERTICAL_BOTTOM;
        text.ReorientMode = PointWorldTextReorientMode_t.POINT_WORLD_TEXT_REORIENT_AROUND_UP;
        text.Teleport(new Vector(point.X, point.Y, point.Z + offset), UprightLabelAngles(), null);
        text.DispatchSpawn();
        (details ? detailLabels : routePointLabels).Add(text);
        if (point.Ride != null)
            movingMarkers.Add(() =>
            {
                if (!text.IsValid)
                    return;
                var p = DisplayPoint(point);
                text.Teleport(new Vector(p.X, p.Y, p.Z + offset), null, null);
            });
    }

    private void DrawRouteMarker(RouteMarkerEdge edge, bool active, SavedRoutePoint[] points)
    {
        var p = points[edge.From];
        bool lettering = RouteWait.Label(p.Movement).Length > 0;
        if (lettering)
        {
            if (!active)
                DrawRouteLettering(edge, p);
            return;
        }
        var next = edge.To >= 0 ? points[edge.To] : null;
        var lines =
            p.Movement == "attack" && p.Attack is { } attack
                ? RouteAttack.Marker(p.X, p.Y, p.Z, p.Yaw, attack)
            : p.Movement == "ladder" ? RouteLadderMarker.Lines(p.X, p.Y, p.Z, p.LadderYaw ?? p.Yaw)
            : RouteArrow
                .Lines(p.X, p.Y, p.Z, next?.X, next?.Y, p.Yaw)
                .Select(l => new RouteLadderMarker.Line(l.X1, l.Y1, l.Z, l.X2, l.Y2, l.Z))
                .ToArray();
        foreach (var line in lines)
        {
            var beam = Utilities.CreateEntityByName<CBeam>("beam");
            if (beam == null)
            {
                routeMarkersDirty = true;
                continue;
            }
            StyleZombieBeam(beam, active, active ? 3.1f : 2.4f);
            beam.Teleport(new Vector(line.X1, line.Y1, line.Z1), new QAngle(0, 0, 0), null);
            beam.EndPos.X = line.X2;
            beam.EndPos.Y = line.Y2;
            beam.EndPos.Z = line.Z2;
            beam.DispatchSpawn();
            routeBeams.Add(new(beam, edge, active, lettering));
        }
    }

    private void DrawRouteConnection(RouteMarkerEdge edge, bool active, SavedRoutePoint[] points)
    {
        var p = points[edge.From];
        var q = points[edge.To];
        var line = RouteConnection.Between(p.X, p.Y, p.Z, q.X, q.Y, q.Z);
        if (line == null)
            return;
        var l = line.Value;
        var beam = Utilities.CreateEntityByName<CBeam>("beam");
        if (beam == null)
        {
            routeMarkersDirty = true;
            return;
        }
        StyleZombieBeam(beam, active, active ? 1.3f : .9f);
        beam.Teleport(new Vector(l.X1, l.Y1, l.Z1), new QAngle(0, 0, 0), null);
        beam.EndPos.X = l.X2;
        beam.EndPos.Y = l.Y2;
        beam.EndPos.Z = l.Z2;
        beam.DispatchSpawn();
        routeBeams.Add(new(beam, edge, active));
        if (p.Ride != null || q.Ride != null)
            movingMarkers.Add(() =>
            {
                if (!beam.IsValid)
                    return;
                var a = DisplayPoint(p);
                var b = DisplayPoint(q);
                if (RouteConnection.Between(a.X, a.Y, a.Z, b.X, b.Y, b.Z) is { } segment)
                    SetRouteLetterBeam(
                        beam,
                        new(segment.X1, segment.Y1, segment.Z1, segment.X2, segment.Y2, segment.Z2)
                    );
            });
    }

    private void ClearRouteMarkers()
    {
        routeLettering.Clear();
        movingMarkers.Clear();
        visiblePlatforms.Clear();
        foreach (var label in routePointLabels.Concat(detailLabels))
            if (label.IsValid)
                label.Remove();
        routePointLabels.Clear();
        detailLabels.Clear();
        foreach (var marker in routeBeams)
            if (marker.Beam.IsValid)
                marker.Beam.Remove();
        routeBeams.Clear();
        routeMarkersDirty = true;
    }
}
