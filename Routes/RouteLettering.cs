using System.Drawing;
using CounterStrikeSharp.API;
using CounterStrikeSharp.API.Core;
using CounterStrikeSharp.API.Modules.Utils;
using Nvm.Routes;

namespace Nvm.ZRTools;

public sealed partial class ZRTools
{
    private sealed class RouteLetterGroup
    {
        public required string Text;
        public required SavedRoutePoint Point;
        public required ulong Viewer;
        public required float Yaw;
        public readonly List<CBeam> Beams = new();
    }

    private readonly List<RouteLetterGroup> routeLettering = new();

    private float RouteLetterYaw(CCSPlayerController viewer, SavedRoutePoint point)
    {
        try
        {
            var eye = GetRouteAimView(viewer).Eye;
            return MathF.Atan2(point.Y - eye.Y, point.X - eye.X) * 180 / MathF.PI;
        }
        catch
        {
            return point.Yaw;
        }
    }

    private void DrawRouteLettering(
        RouteMarkerEdge edge,
        SavedRoutePoint point,
        ulong? owner = null,
        string? text = null
    )
    {
        foreach (var viewer in Utilities.GetPlayers().Where(MarkerViewer))
        {
            if (owner.HasValue && owner != viewer.SteamID)
                continue;
            var group = new RouteLetterGroup
            {
                Text = text ?? RouteWait.Label(point.Movement),
                Point = point,
                Viewer = viewer.SteamID,
                Yaw = RouteLetterYaw(viewer, point),
            };
            foreach (var line in RouteBeamText.Lines(group.Text, point.X, point.Y, point.Z, group.Yaw))
            {
                var beam = Utilities.CreateEntityByName<CBeam>("beam");
                if (beam == null)
                {
                    routeMarkersDirty = true;
                    continue;
                }
                bool selected =
                    routeViewerEdges.TryGetValue(viewer.Slot, out var edges)
                    && RouteMarkerSelection.PointSelected(edges, edge.From);
                StyleZombieBeam(beam, selected, selected ? .8f : .6f);
                SetRouteLetterBeam(beam, line);
                beam.DispatchSpawn();
                group.Beams.Add(beam);
                routeBeams.Add(new(beam, edge, false, true, viewer.SteamID));
            }
            routeLettering.Add(group);
        }
    }

    private static void SetRouteLetterBeam(CBeam beam, RouteLadderMarker.Line line)
    {
        beam.Teleport(new Vector(line.X1, line.Y1, line.Z1), new QAngle(0, 0, 0), null);
        beam.EndPos.X = line.X2;
        beam.EndPos.Y = line.Y2;
        beam.EndPos.Z = line.Z2;
        Utilities.SetStateChanged(beam, "CBeam", "m_vecEndPos");
    }

    private void UpdateRouteLettering(CCSPlayerController[] viewers)
    {
        // Runs with the existing one-second marker refresh; no traces or per-tick geometry.
        foreach (var group in routeLettering)
        {
            var viewer = viewers.FirstOrDefault(v => v.SteamID == group.Viewer);
            if (viewer == null)
                continue;
            var p = DisplayPoint(group.Point);
            float yaw = RouteLetterYaw(viewer, p);
            if (p.Ride == null && Math.Abs((yaw - group.Yaw + 540) % 360 - 180) < 5)
                continue;
            group.Yaw = yaw;
            var lines = RouteBeamText.Lines(group.Text, p.X, p.Y, p.Z, yaw);
            for (int i = 0; i < Math.Min(lines.Length, group.Beams.Count); i++)
                if (group.Beams[i].IsValid)
                    SetRouteLetterBeam(group.Beams[i], lines[i]);
        }
    }
}
